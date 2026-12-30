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

/// <summary>A small fighter without a pilot. It circles its station, and flies out at whoever the station is angry at.</summary>
public sealed class Stinger : ITarget
{
    public const double FullHealth = 30;
    public const double Reach = 700;              // from the station, so that it never leaves it alone
    public const int Score = 25;
    public const int Experience = 10;
    public const int Coins = 5;
    private const double Speed = 300;             // on hard
    private const double TurnRate = 3.2;          // radians per second
    private const double Circle = 215;            // when it is calm
    private const double TooClose = 130;          // then it swings away
    private const double SwingSeconds = 0.9;
    private const double Sight = 430;             // how near it wants to be to fire
    private const double FirePause = 1.2;         // seconds
    private const double Damage = 5;              // on hard

    /// <summary>How far off it may aim, in radians, for each difficulty.</summary>
    private static readonly double[] AimError = [0.35, 0.22, 0.12];

    private readonly Station _station;
    private double _swinging;
    private double _untilFire = FirePause;

    public Stinger(int id, Station station, double angle)
    {
        (Id, _station, Angle) = (id, station, angle);
        (X, Y) = (station.X, station.Y);
    }

    public int Id { get; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public double Angle { get; private set; }
    public double VelocityX { get; private set; }
    public double VelocityY { get; private set; }
    public double Radius => 13;
    public double Health { get; private set; } = FullHealth;
    public bool Alive => Health > 0;
    public bool Solid => Alive;
    public int? Team => Station.NoTeam;
    /// <summary>The ship that destroyed it, if it was a ship.</summary>
    public Ship? KilledBy { get; private set; }

    public void TakeDamage(double amount, Ship? by = null)
    {
        if (!Alive) return;
        Health = Math.Max(0, Health - amount);
        if (by is null) return;
        _station.Provoke(by);
        if (!Alive) KilledBy = by;
    }

    internal void Step(World world, MonsterSkill skill, double seconds, Random random)
    {
        if (!Alive) return;
        (_swinging, _untilFire) = (_swinging - seconds, _untilFire - seconds);
        var prey = world.Ships.Where(s => _station.IsAngryAt(s) && s.Solid && !s.InBase && world.Room(s, _station.X, _station.Y) < Reach).MinBy(s => world.Room(s, X, Y));
        var speed = Speed * skill.Speed;
        double wanted;
        if (prey is null)
        {
            // Around the station, nearer or farther depending on where it is.
            var (outX, outY) = (WrapMath.Delta(_station.X, X, world.Width), WrapMath.Delta(_station.Y, Y, world.Height));
            var away = Math.Sqrt(outX * outX + outY * outY) - Circle;
            wanted = (away < -Circle + 5 ? Angle : Math.Atan2(outY, outX)) + Math.PI / 2 * (1 + Math.Clamp(away / 90, -1, 1));
            speed *= 0.6;
        }
        else
        {
            var (dx, dy) = (WrapMath.Delta(X, prey.X, world.Width), WrapMath.Delta(Y, prey.Y, world.Height));
            var distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance < TooClose) _swinging = SwingSeconds;
            var flight = distance / ShotClass.Of(ShotKind.Basic).Speed;
            var aim = Math.Atan2(dy + prey.VelocityY * flight, dx + prey.VelocityX * flight);
            // Each swings to its own side, so that they don't fly on top of each other.
            wanted = aim + (_swinging > 0 ? Id % 2 == 0 ? 2.3 : -2.3 : 0);
            if (_swinging <= 0 && _untilFire <= 0 && distance < Sight && Math.Abs(WrapMath.Delta(Angle, aim, 2 * Math.PI)) < 0.3)
            {
                var error = (random.NextDouble() * 2 - 1) * AimError[(int)world.Difficulty];
                world.FireNeutral(X + Math.Cos(Angle) * 18, Y + Math.Sin(Angle) * 18, aim + error, Damage * skill.Damage);
                _untilFire = FirePause * (0.8 + random.NextDouble() * 0.4);
            }
        }

        var most = TurnRate * seconds;
        Angle = WrapMath.Wrap(Angle + Math.Clamp(WrapMath.Delta(Angle, wanted, 2 * Math.PI), -most, most), 2 * Math.PI);
        (VelocityX, VelocityY) = (Math.Cos(Angle) * speed, Math.Sin(Angle) * speed);
        (X, Y) = (WrapMath.Wrap(X + VelocityX * seconds, world.Width), WrapMath.Wrap(Y + VelocityY * seconds, world.Height));
    }
}
