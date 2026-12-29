namespace Asteroids.Server.Game;

/// <summary>One of a swarm. Moths can't resist the flame of an engine, and forget a ship that stops thrusting.</summary>
public sealed class GlowMoth : Monster
{
    public const int Swarm = 5;
    private const double FullHealth = 20;
    private const double Size = 13;
    private const double Speed = 460;
    private const double TurnRate = 4.5;      // radians per second
    private const double Bite = 10;
    private const double BitePause = 1.6;     // seconds
    private const double Emerging = 0.8;      // seconds before it can bite
    private const double Remembers = 0.7;     // seconds after a flame went out

    private readonly MonsterPart[] _parts;
    private double _untilBite = Emerging;
    private double _wander;
    private Ship? _flame;
    private double _forgetsIn;

    public GlowMoth(int id, double x, double y, double angle, Difficulty difficulty) : base(id, x, y, FullHealth * MonsterSkill.Of(difficulty).Health)
    {
        Angle = _wander = angle;
        _parts = [new MonsterPart(this, Size)];
    }

    public override MonsterKind Kind => MonsterKind.Moth;
    public override int Level => 1;
    public override MonsterReward Reward => new(Experience: 10, Score: 20, Coins: 5);
    public override IReadOnlyList<MonsterPart> Parts => _parts;

    protected override void Move(World world, MonsterSkill skill, double seconds, Random random)
    {
        _untilBite -= seconds;
        _forgetsIn -= seconds;
        _wander += (random.NextDouble() - 0.5) * 6 * seconds;
        if (FindPrey(world, skill.Sight, s => s.Input.Thrust) is { } seen) (_flame, _forgetsIn) = (seen, Remembers);
        else if (_forgetsIn <= 0 || _flame is not { Solid: true } || !Harms(_flame)) _flame = null;

        var wanted = _wander;
        if (AwayFromBases(world, 150) is { } away) _wander = wanted = away;
        else if (_flame is not null)
        {
            var (dx, dy) = Towards(world, _flame.X, _flame.Y);
            wanted = Math.Atan2(dy, dx) + (_untilBite > 0.5 && Age > Emerging ? 2.6 : 0);
        }
        else if (AroundFriend(world) is { } around) wanted = around;
        else if (Friends(world).MaxBy(m => Distance(world, m.X, m.Y)) is { } friend && Distance(world, friend.X, friend.Y) > 110)
        {
            var (dx, dy) = Towards(world, friend.X, friend.Y);
            wanted = Math.Atan2(dy, dx);
        }
        // They keep a little apart, so that a swarm looks like one.
        if (Friends(world).FirstOrDefault(m => Distance(world, m.X, m.Y) < 30) is { } near)
        {
            var (dx, dy) = Towards(world, near.X, near.Y);
            wanted = Math.Atan2(-dy, -dx);
        }
        Turn(wanted, TurnRate * seconds);
        Advance(world, Angle + 0.6 * Math.Sin(Age * 9 + Id), _flame is not null ? Speed * skill.Speed : KeepUp(world, Speed * skill.Speed * (Friend is null ? 0.35 : 0.6)), seconds, Size);
        (_parts[0].X, _parts[0].Y) = (X, Y);

        if (_untilBite > 0 || _flame is null || _flame.InBase || Distance(world, _flame.X, _flame.Y) > Size + _flame.Radius) return;
        world.Bite(this, _flame, Bite * skill.Damage);
        _untilBite = BitePause;
    }

    private IEnumerable<Monster> Friends(World world) => world.Monsters.Where(m => m != this && m is GlowMoth && m.Alive && Distance(world, m.X, m.Y) < 500);
}
