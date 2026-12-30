namespace Asteroids.Server.Game;

/// <summary>What everyone can earn by destroying a station. The experience is for each ship that helped, and the score for the last hit.</summary>
public sealed record StationReward(int Experience, int Score, int Coins, params IReadOnlyList<DropLevel> Loot);

/// <summary>
/// A space station that belongs to no team. It leaves everyone alone until somebody hurts it or its Stingers.
/// Then its guns and Stingers go for that ship, until it has kept away for a while.
/// The shield has to be shot down before the health, and grows back when nobody attacks. The health doesn't.
/// </summary>
public sealed class Station : ITarget
{
    /// <summary>The side of its shots. They hit both teams, but not the station itself or its Stingers.</summary>
    public const int NoTeam = -1;
    public const int Color = World.MaxShips + 2;  // after the colors of the teams

    public const double Arrives = 30;             // seconds from the warning until it is there
    public const double ShieldRadius = 130;
    public const double Hull = 96;                // what is hit when the shield is gone
    private const double FullShield = 900;
    private const double FullHealth = 1500;
    private const double Alone = 10;              // seconds without a hit until the shield grows back
    private const double ShieldPerSecond = 60;
    public const double AngrySeconds = 8;         // after the last hit
    public const double HelpedSeconds = 30;       // whoever hit it this lately shares the experience
    private const int Guns = 2;
    private const double GunDamage = 10;          // on hard
    private const double LaunchPause = 15;        // seconds until a lost Stinger is replaced
    private const double FirstLaunches = 0.6;     // seconds between the first ones

    private readonly BaseGun[] _guns = [.. Enumerable.Range(0, Guns).Select(_ => new BaseGun())];
    private readonly List<Stinger> _stingers = [];
    private readonly Dictionary<Ship, double> _angryAt = [];
    private readonly Dictionary<Ship, double> _helpers = [];
    private readonly int _most;
    private double _sinceHit = double.MaxValue;
    private double _untilLaunch;
    private int _launched;

    public Station(double x, double y, Difficulty difficulty)
    {
        var share = MonsterSkill.Of(difficulty).Health;
        (X, Y) = (x, y);
        MaxShield = Shield = FullShield * share;
        MaxHealth = Health = FullHealth * share;
        _most = difficulty == Difficulty.Easy ? 2 : 3;
    }

    public double X { get; }
    public double Y { get; }
    public double MaxShield { get; }
    public double MaxHealth { get; }
    public double Shield { get; private set; }
    public double Health { get; private set; }
    public double Age { get; private set; }
    /// <summary>Seconds until it is there. Everything passes through it before that.</summary>
    public double ArrivesIn => Math.Max(0, Arrives - Age);
    public bool Alive => Health > 0;
    public double Radius => Shield > 0 ? ShieldRadius : Hull;
    public bool Solid => Alive && ArrivesIn <= 0;
    public int? Team => NoTeam;
    public bool Angry => _angryAt.Count > 0;
    public IEnumerable<double> GunAngles => _guns.Select(gun => gun.Angle);
    public IReadOnlyList<Stinger> Stingers => _stingers;
    /// <summary>The ship that destroyed it, if it was a ship.</summary>
    public Ship? KilledBy { get; private set; }
    /// <summary>Everyone who has hit it lately.</summary>
    public IEnumerable<Ship> Helpers => _helpers.Keys;
    public static StationReward Reward { get; } = new(Experience: 200, Score: 400, Coins: 80, DropLevel.Rare, DropLevel.Rare, DropLevel.Good, DropLevel.Good, DropLevel.Good);

    public bool IsAngryAt(Ship ship) => _angryAt.ContainsKey(ship);

    public void TakeDamage(double amount, Ship? by = null)
    {
        if (!Solid) return;
        var absorbed = Math.Min(Shield, amount);
        Shield -= absorbed;
        Health = Math.Max(0, Health - (amount - absorbed));
        _sinceHit = 0;
        if (by is null) return;
        Provoke(by);
        _helpers[by] = HelpedSeconds;
        if (!Alive) KilledBy = by;
    }

    /// <summary>Makes it angry at a ship.</summary>
    public void Provoke(Ship by) => _angryAt[by] = AngrySeconds;

    public void Step(World world, double seconds, Random random)
    {
        Age += seconds;
        if (!Solid) return;
        CountDown(_angryAt, ship => ship.Alive && world.Ships.Contains(ship));
        CountDown(_helpers, world.Ships.Contains);
        _sinceHit += seconds;
        if (_sinceHit > Alone) Shield = Math.Min(MaxShield, Shield + ShieldPerSecond * seconds);

        var skill = MonsterSkill.Of(world.Difficulty);
        // As far as ordinary shots reach, so that nobody can attack without being shot at.
        var targets = _angryAt.Keys.Where(s => s.Solid && !s.InBase && world.Room(s, X, Y) + s.Radius < BaseGun.AnswerRange).OrderBy(s => world.Room(s, X, Y)).ToList();
        for (var i = 0; i < _guns.Length; i++)
        {
            (double, double, double, double)? target = targets.Count == 0 ? null : targets[i % targets.Count] is var ship
                ? (WrapMath.Delta(X, ship.X, world.Width), WrapMath.Delta(Y, ship.Y, world.Height), ship.VelocityX, ship.VelocityY) : null;
            if (_guns[i].Step(seconds, target, world.Difficulty, random) is { } angle)
                world.FireNeutral(X + Math.Cos(angle) * (ShieldRadius + 8), Y + Math.Sin(angle) * (ShieldRadius + 8), angle, GunDamage * skill.Damage);
        }

        foreach (var stinger in _stingers) stinger.Step(world, skill, seconds, random);
        if (_stingers.RemoveAll(s => !s.Alive) > 0) _untilLaunch = Math.Max(_untilLaunch, LaunchPause);
        if (_stingers.Count >= _most) return;
        _untilLaunch -= seconds;
        if (_untilLaunch > 0) return;
        _stingers.Add(new Stinger(++_launched, this, _launched * 2.4));
        _untilLaunch = _launched < _most ? FirstLaunches : LaunchPause;

        void CountDown(Dictionary<Ship, double> ships, Func<Ship, bool> stays)
        {
            foreach (var ship in ships.Keys.ToList())
                if ((ships[ship] -= seconds) <= 0 || !stays(ship)) ships.Remove(ship);
        }
    }
}

/// <summary>A small fighter that circles its station, and flies out at whoever the station is angry at.</summary>
public sealed class Stinger(int id, Station station, double angle) : Fighter(id, station, angle)
{
    public const double Reach = 700;              // from the station, so that it never leaves it alone

    public override int? Team => Station.NoTeam;

    protected override void WasHitBy(Ship by) => station.Provoke(by);

    internal void Step(World world, MonsterSkill skill, double seconds, Random random)
    {
        if (!Alive) return;
        var prey = world.Ships.Where(s => station.IsAngryAt(s) && s.Solid && !s.InBase && world.Room(s, station.X, station.Y) < Reach).MinBy(s => world.Room(s, X, Y));
        if (Fly(world, station, prey, seconds, random) is { } aim)
            world.FireNeutral(X + Math.Cos(Angle) * Nose, Y + Math.Sin(Angle) * Nose, aim, Damage * skill.Damage);
    }
}
