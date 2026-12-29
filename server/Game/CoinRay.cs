namespace Asteroids.Server.Game;

/// <summary>A burning spot that a coin ray left behind.</summary>
public sealed record Ember(double X, double Y, double LitAt);

/// <summary>Glides around and swallows coins that nobody picked up. It never attacks, but flees when it is hit, and leaves a burning trail.</summary>
public sealed class CoinRay : Monster
{
    public const double Burns = 2.5;          // seconds that a spot of the trail is hot
    public const double EmberRadius = 16;
    private const double FullHealth = 200;
    private const double Size = 30;
    private const double Speed = 120;
    private const double FleeSpeed = 330;
    private const double TurnRate = 1.8;      // radians per second
    private const double FleeSeconds = 3.5;
    private const double EmberApart = 0.08;   // seconds
    private const double BurnDamage = 8;
    private const double BurnPause = 0.6;     // seconds, for each ship
    /// <summary>Until then a coin is left for the ships.</summary>
    private const double CoinAge = 7;
    private const double FetchRange = 600;

    private readonly MonsterPart[] _parts;
    private readonly List<Ember> _trail = [];
    private readonly Dictionary<Ship, double> _burnedAt = [];
    private double _wander;
    private double _flees;
    private double _untilEmber;
    private double _lastHealth;
    private int _eaten;

    public CoinRay(int id, double x, double y, double angle, Difficulty difficulty) : base(id, x, y, FullHealth * MonsterSkill.Of(difficulty).Health)
    {
        Angle = _wander = angle;
        _lastHealth = Health;
        _parts = [new MonsterPart(this, Size)];
    }

    public override MonsterKind Kind => MonsterKind.Ray;
    public override int Level => 2;
    public override MonsterReward Reward => new(Experience: 80, Score: 150, Coins: 25 + _eaten, DropLevel.Good);
    public override IReadOnlyList<MonsterPart> Parts => _parts;
    public override IReadOnlyList<Ember> Trail => _trail;

    protected override void Move(World world, MonsterSkill skill, double seconds, Random random)
    {
        _wander += (random.NextDouble() - 0.5) * 2 * seconds;
        _flees = Friend is not null ? 0 : Health < _lastHealth ? FleeSeconds : _flees - seconds;
        _lastHealth = Health;

        var wanted = _wander;
        var speed = _flees > 0 || Friend is not null ? FleeSpeed * skill.Speed : Speed;
        var coin = world.Pickups.Where(p => IsFood(world, p)).MinBy(p => Distance(world, p.X, p.Y));
        if (AwayFromBases(world, 200) is { } away) _wander = wanted = away;
        else if (_flees > 0 && Attacker is { } hunter)
        {
            var (dx, dy) = Towards(world, hunter.X, hunter.Y);
            _wander = wanted = Math.Atan2(-dy, -dx) + 0.5 * Math.Sin(Age * 3);
        }
        else if (coin is not null)
        {
            var (dx, dy) = Towards(world, coin.X, coin.Y);
            wanted = Math.Atan2(dy, dx);
        }
        else (wanted, speed) = (AroundFriend(world) ?? wanted, KeepUp(world, speed));
        Turn(wanted, TurnRate * (_flees > 0 || Friend is not null ? 2 : 1) * seconds);
        Advance(world, Angle, speed, seconds, Size);
        (_parts[0].X, _parts[0].Y) = (X, Y);

        foreach (var near in world.Pickups.Where(p => IsFood(world, p) && Distance(world, p.X, p.Y) < Size + Pickup.Radius))
        {
            near.Taken = true;
            if (Friend is not null) near.GiveTo(Friend);
            else _eaten += near.Value;
        }

        _trail.RemoveAll(e => Age - e.LitAt > Burns);
        _untilEmber -= seconds;
        if ((_flees > 0 || Friend is not null) && _untilEmber <= 0)
        {
            _untilEmber = EmberApart;
            _trail.Add(new Ember(WrapMath.Wrap(X - Math.Cos(Angle) * Size, world.Width), WrapMath.Wrap(Y - Math.Sin(Angle) * Size, world.Height), Age));
        }
        foreach (var ship in world.Ships.Where(s => s.Solid && Harms(s) && !world.UnderUmbrella(s) && Age - _burnedAt.GetValueOrDefault(s, -BurnPause) >= BurnPause))
        {
            if (!_trail.Any(e => world.Room(ship, e.X, e.Y) < EmberRadius)) continue;
            _burnedAt[ship] = Age;
            ship.TakeDamage(BurnDamage * skill.Damage, Friend);
        }
    }

    /// <summary>A friend gets all coins nearby at once. Otherwise it only takes what the ships have left.</summary>
    private bool IsFood(World world, Pickup pickup) => pickup is { Kind: PickupKind.Coin, Taken: false }
        && (Friend is { } friend ? world.Room(friend, pickup.X, pickup.Y) < FetchRange : pickup.Age > CoinAge);
}
