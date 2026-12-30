namespace Asteroids.Server.Game;

/// <summary>A small fighter that defends a home base against opponents, monsters, and rocks that are about to hit it.</summary>
public sealed class Drone(int id, HomeBase home, double angle) : Fighter(id, home, angle)
{
    public override int? Team => home.Side;

    protected override void WasHitBy(Ship by) => home.Drones.Provoke(by);

    internal void Step(World world, ITarget? prey, double seconds, Random? random)
    {
        if (Alive && Fly(world, home, prey, seconds, random) is { } aim)
            world.FireFor(home, X + Math.Cos(Angle) * Nose, Y + Math.Sin(Angle) * Nose, aim, Damage * MonsterSkill.Of(world.Difficulty).Damage);
    }
}

/// <summary>
/// The drones of a base. The team first buys the system, which comes with a full set, and later only the drones that were lost.
/// They are launched one at a time, so it takes a while until all of them fly.
/// </summary>
public sealed class BaseDrones(HomeBase home)
{
    public const int Most = 5;
    public const double LaunchPause = 10;         // seconds between two launches
    /// <summary>Coins for the system with its first drones, and for each new drone after that.</summary>
    public const int SystemPrice = 150;
    public const int Price = 15;
    /// <summary>How near to the base an opponent may come, about as far as the guns of a base reach.</summary>
    public const double Range = 700;
    private const double RockAhead = 6;           // seconds before a rock hits the base
    private const double AngrySeconds = 5;        // after a hit on a drone

    private readonly List<Drone> _flying = [];
    private double _untilLaunch;
    private int _launched;
    private Ship? _provokedBy;
    private double _angryFor;

    /// <summary>Whether the team has bought the system.</summary>
    public bool Installed { get; private set; }
    public IReadOnlyList<Drone> Flying => _flying;
    /// <summary>Paid for, but not launched yet.</summary>
    public int Waiting { get; private set; }
    /// <summary>Seconds until the next one is launched, if one is waiting.</summary>
    public double NextIn => Waiting > 0 ? Math.Max(0, _untilLaunch) : 0;
    public int Missing => Most - _flying.Count - Waiting;

    /// <summary>What a ship with this many coins would buy now, or null when there is nothing to buy, or too few coins. When they aren't enough for all missing drones, it is for some of them.</summary>
    public (int Drones, int Price)? Offer(int coins)
    {
        if (!Installed) return coins >= SystemPrice ? (Most, SystemPrice) : null;
        var count = Math.Min(Missing, coins / Price);
        return count > 0 ? (count, count * Price) : null;
    }

    public void Add(int drones)
    {
        Installed = true;
        Waiting += Math.Min(drones, Missing);
    }

    /// <summary>Makes them go for a ship that hit one of them from far away.</summary>
    internal void Provoke(Ship by) => (_provokedBy, _angryFor) = (by, AngrySeconds);

    public void Reset()
    {
        _flying.Clear();
        (Installed, Waiting, _untilLaunch, _provokedBy, _angryFor) = (false, 0, 0, null, 0);
    }

    /// <param name="active">Whether they attack. They only circle when the team has no ships.</param>
    internal void Step(World world, bool active, double seconds, Random? random)
    {
        _angryFor -= seconds;
        _flying.RemoveAll(d => !d.Alive);
        _untilLaunch = Math.Max(0, _untilLaunch - seconds);
        if (Waiting > 0 && _untilLaunch <= 0)
        {
            Waiting--;
            _flying.Add(new Drone(++_launched, home, _launched * 2.4));
            _untilLaunch = LaunchPause;
        }
        if (_flying.Count == 0) return;

        double Away(ITarget target) => world.Room(target, home.X, home.Y);
        List<ITarget> prey = active ? [.. world.Ships.Where(s => s.Side != home.Side && s is { Solid: true, InBase: false }
            && Away(s) < (home.WasJustHitBy(s) || s == _provokedBy && _angryFor > 0 ? BaseGun.AnswerRange : Range))] : [];
        if (active && prey.Count == 0) prey = [.. world.Monsters.SelectMany(m => m.Parts).Where(p => p.Solid && p.Team != home.Side && Away(p) < Range)];
        if (active && prey.Count == 0) prey = [.. world.Rocks.Where(r => r.Alive && Away(r) < Range && home.HitsIn(r, world.Width, world.Height) < RockAhead)];
        foreach (var drone in _flying) drone.Step(world, prey.MinBy(t => world.Room(t, drone.X, drone.Y)), seconds, random);
    }
}
