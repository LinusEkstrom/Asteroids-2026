namespace Asteroids.Server.Game;

/// <summary>An arm that strikes in a straight line. For a moment it only shows where, and then it hits everything along it.</summary>
public sealed class Strike(double angle, double length)
{
    public const double Warning = 0.9;        // seconds until it hits
    public const double Lifetime = 1.4;       // seconds
    public const double HalfWidth = 22;

    public double Angle { get; } = angle;
    public double Length { get; } = length;
    public double Age { get; set; }
    public bool HasHit { get; set; }
}

/// <summary>
/// The boss, equally far from both bases. It stays where it is and strikes with long arms, farther out at a ship that hurts it.
/// When everyone is in one team, it goes for their base instead. It heals when it is left alone.
/// </summary>
public sealed class StarKraken : Monster
{
    public const double Sleeps = 30;          // seconds from the warning until it wakes up
    public const int TeamCoins = 50;          // for each ship in the team that beats it
    public const double PowerSeconds = 90;    // of double damage to the other base
    public const double Reach = 400;
    public const double AnswerReach = 660;
    private const double FullHealth = 2500;
    private const double Size = 62;
    private const double Damage = 40;
    private const double BaseDamage = 60;
    private const double StrikePause = 1.3;   // seconds, on hard
    private const double Alone = 10;          // seconds without a hit until it heals
    private const double HealPerSecond = 100;
    private const double Speed = 55;

    private readonly MonsterPart[] _parts;
    private readonly List<Strike> _strikes = [];
    private double _untilStrike = 1;
    private double _sinceHit;
    private double _lastHealth;

    public StarKraken(int id, double x, double y, Difficulty difficulty) : base(id, x, y, FullHealth * MonsterSkill.Of(difficulty).Health)
    {
        _lastHealth = Health;
        _parts = [new MonsterPart(this, Size)];
    }

    public override MonsterKind Kind => MonsterKind.Kraken;
    public override int Level => 5;
    public override MonsterReward Reward => new(Experience: 300, Score: 500, Coins: 100, DropLevel.Rare, DropLevel.Rare, DropLevel.Good, DropLevel.Good, DropLevel.Good);
    public override IReadOnlyList<MonsterPart> Parts => _parts;
    public override IReadOnlyList<Strike> Strikes => _strikes;
    public override double WakesIn => Math.Max(0, Sleeps - Age);
    /// <summary>A base gun can finish it, and then the ship that hit it last still gets the honor.</summary>
    protected override bool RemembersAttacker => true;

    protected override void Move(World world, MonsterSkill skill, double seconds, Random random)
    {
        if (WakesIn > 0) return;
        _sinceHit = Health < _lastHealth ? 0 : _sinceHit + seconds;
        if (_sinceHit > Alone) Heal(HealPerSecond * seconds);
        _lastHealth = Health;

        var target = world.OnlySide is { } side ? world.Bases[side] : null;
        if (target is { Health: > 0 } && Distance(world, target.X, target.Y) > Reach)
        {
            var (dx, dy) = Towards(world, target.X, target.Y);
            Advance(world, Math.Atan2(dy, dx), Speed, seconds, Size);
            (_parts[0].X, _parts[0].Y) = (X, Y);
        }

        foreach (var strike in _strikes)
        {
            strike.Age += seconds;
            if (strike.HasHit || strike.Age < Strike.Warning) continue;
            strike.HasHit = true;
            foreach (var ship in world.Ships.Where(s => s.Solid && !world.UnderUmbrella(s) && Along(world, strike, s) < Strike.HalfWidth + s.Radius))
                world.Bite(this, ship, Damage * skill.Damage);
            if (target is not null && Along(world, strike, target) < HomeBase.Size) target.TakeRock(BaseDamage * skill.Damage);
        }
        _strikes.RemoveAll(s => s.Age >= Strike.Lifetime);

        _untilStrike -= seconds;
        if (_untilStrike > 0) return;
        var prey = world.Ships.Where(s => s.Solid && !world.UnderUmbrella(s))
            .Where(s => Distance(world, s.X, s.Y) < (s == Attacker ? AnswerReach : Reach)).ToList();
        (double X, double Y)? at = prey.Count > 0 ? prey[random.Next(prey.Count)] is var chosen ? (chosen.X, chosen.Y) : null
            : target is not null && Distance(world, target.X, target.Y) < Reach + 20 ? (target.X, target.Y) : null;
        if (at is not { } aim) return;
        var (aimX, aimY) = Towards(world, aim.X, aim.Y);
        // It strikes a bit past the ship, so backing off isn't enough. Move aside.
        _strikes.Add(new Strike(Math.Atan2(aimY, aimX), Math.Min(AnswerReach, Math.Sqrt(aimX * aimX + aimY * aimY) + 60)));
        _untilStrike = StrikePause / skill.Speed;
    }

    /// <summary>How far something is from the line of an arm.</summary>
    private double Along(World world, Strike strike, ITarget target)
    {
        var (dx, dy) = Towards(world, target.X, target.Y);
        var (alongX, alongY) = (Math.Cos(strike.Angle), Math.Sin(strike.Angle));
        var part = Math.Clamp(dx * alongX + dy * alongY, 0, strike.Length);
        return Math.Sqrt(Math.Pow(dx - alongX * part, 2) + Math.Pow(dy - alongY * part, 2));
    }
}
