namespace Asteroids.Server.Game;

public enum MonsterKind { Worm, Moth, Ray, Kraken }

/// <summary>What everyone can earn by destroying a monster.</summary>
public sealed record MonsterReward(int Experience, int Score, int Coins, bool PowerUp);

/// <summary>How dangerous monsters are for each difficulty.</summary>
/// <param name="Damage">Compared to hard.</param>
/// <param name="Speed">Compared to hard.</param>
/// <param name="Sight">How far away they notice ships.</param>
/// <param name="Glow">How clearly light shines out of a rock that hides one, from 0 to 1.</param>
public sealed record MonsterSkill(double Damage, double Health, double Speed, double Sight, double Glow)
{
    private static readonly MonsterSkill[] All =
    [
        new(Damage: 0.6, Health: 0.6, Speed: 0.6, Sight: 380, Glow: 1),
        new(Damage: 0.8, Health: 0.85, Speed: 0.8, Sight: 480, Glow: 0.75),
        new(Damage: 1, Health: 1, Speed: 1, Sight: 620, Glow: 0.45),
    ];

    public static MonsterSkill Of(Difficulty difficulty) => All[(int)difficulty];
}

/// <summary>Something that lives between the bases. It belongs to no team, and anyone can hunt it.</summary>
public abstract class Monster(int id, double x, double y, double health)
{
    public int Id { get; } = id;
    public abstract MonsterKind Kind { get; }
    public double X { get; set; } = x;
    public double Y { get; set; } = y;
    public double Angle { get; protected set; }
    public double VelocityX { get; protected set; }
    public double VelocityY { get; protected set; }
    public double Age { get; private set; }
    public double Health { get; protected set; } = health;
    public double MaxHealth { get; protected set; } = health;
    public bool Alive => Health > 0;
    public abstract MonsterReward Reward { get; }

    /// <summary>Everything that can be hit, with the head first.</summary>
    public abstract IReadOnlyList<MonsterPart> Parts { get; }

    /// <summary>Burning spots that hurt ships.</summary>
    public virtual IReadOnlyList<Ember> Trail => [];
    public virtual IReadOnlyList<Strike> Strikes => [];
    /// <summary>Seconds until it wakes up. Nothing can hurt it before that.</summary>
    public virtual double WakesIn => 0;
    protected virtual bool RemembersAttacker => false;
    private Ship? _lastAttacker;

    /// <summary>The ship that hit it last, for as long as it is angry about it.</summary>
    protected Ship? Attacker { get; private set; }
    private double _angryFor;
    private const double AngrySeconds = 5;

    /// <summary>The ship that destroyed it, if it was a ship.</summary>
    public Ship? KilledBy { get; private set; }

    public void TakeDamage(double amount, Ship? by)
    {
        if (!Alive || WakesIn > 0) return;
        Health = Math.Max(0, Health - amount);
        if (by is not null) (Attacker, _lastAttacker, _angryFor) = (by, by, AngrySeconds);
        if (!Alive) KilledBy = by ?? (RemembersAttacker ? _lastAttacker : null);
    }

    public void Step(World world, double seconds, Random random)
    {
        Age += seconds;
        _angryFor -= seconds;
        if (_angryFor <= 0 || Attacker is not { Alive: true }) Attacker = null;
        Move(world, MonsterSkill.Of(world.Difficulty), seconds, random);
    }

    protected void Heal(double amount) => Health = Math.Min(MaxHealth, Health + amount);

    protected abstract void Move(World world, MonsterSkill skill, double seconds, Random random);

    protected (double X, double Y) Towards(World world, double x, double y) =>
        (WrapMath.Delta(X, x, world.Width), WrapMath.Delta(Y, y, world.Height));

    protected double Distance(World world, double x, double y)
    {
        var (dx, dy) = Towards(world, x, y);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Whoever attacked it, or else the nearest ship that it can see. Ships in their base are out of reach.</summary>
    protected Ship? FindPrey(World world, double sight, Func<Ship, bool>? wanted = null)
    {
        if (wanted is null && Attacker is { Solid: true } attacker && !world.UnderUmbrella(attacker) && Distance(world, attacker.X, attacker.Y) < sight * 2) return attacker;
        var nearest = world.Ships.Where(s => s.Solid && !world.UnderUmbrella(s) && (wanted is null || wanted(s))).MinBy(s => Distance(world, s.X, s.Y));
        return nearest is not null && Distance(world, nearest.X, nearest.Y) < sight ? nearest : null;
    }

    /// <summary>The way out when it has come too near a base, or null.</summary>
    protected double? AwayFromBases(World world, double room)
    {
        foreach (var home in world.Bases)
        {
            var (dx, dy) = Towards(world, home.X, home.Y);
            if (Math.Sqrt(dx * dx + dy * dy) < HomeBase.Size + room) return Math.Atan2(-dy, -dx);
        }
        return null;
    }

    /// <summary>Goes on in the direction that it faces, but never into a base.</summary>
    protected void Advance(World world, double angle, double speed, double seconds, double radius)
    {
        (VelocityX, VelocityY) = (Math.Cos(angle) * speed, Math.Sin(angle) * speed);
        X = WrapMath.Wrap(X + VelocityX * seconds, world.Width);
        Y = WrapMath.Wrap(Y + VelocityY * seconds, world.Height);
        foreach (var home in world.Bases)
        {
            var (dx, dy) = Towards(world, home.X, home.Y);
            var distance = Math.Sqrt(dx * dx + dy * dy);
            var least = HomeBase.Size + radius;
            if (distance >= least || distance < 1) continue;
            X = WrapMath.Wrap(home.X - dx / distance * least, world.Width);
            Y = WrapMath.Wrap(home.Y - dy / distance * least, world.Height);
        }
    }

    protected void Turn(double wanted, double most)
    {
        Angle = WrapMath.Wrap(Angle + Math.Clamp(WrapMath.Delta(Angle, wanted, 2 * Math.PI), -most, most), 2 * Math.PI);
    }
}

/// <summary>A part of a monster that can be hit. Hits anywhere hurt the whole monster.</summary>
public sealed class MonsterPart(Monster monster, double radius) : ITarget
{
    public Monster Monster { get; } = monster;
    public double X { get; set; } = monster.X;
    public double Y { get; set; } = monster.Y;
    public double Radius { get; } = radius;
    public bool Solid => Monster is { Alive: true, WakesIn: <= 0 };
    public void TakeDamage(double amount, Ship? by = null) => Monster.TakeDamage(amount, by);
}

/// <summary>Hides in a huge rock and bursts out when it breaks. It winds after ships and bites them, and eats rocks to grow longer.</summary>
public sealed class Worm : Monster
{
    public const double FullHealth = 300;
    public const int FirstLength = 7;
    public const int MostLength = 13;
    private const double HeadRadius = 20;
    private const double BodyRadius = 15;
    private const double Spacing = 21;
    private const double Speed = 250;
    private const double TurnRate = 2.2;       // radians per second
    private const double Bite = 20;
    private const double BitePause = 1.4;      // seconds
    private const double Emerging = 0.9;       // seconds before it can bite
    private const double GrowHealth = 25;
    private const double FoodSight = 700;

    private readonly List<MonsterPart> _parts = [];
    private double _untilBite = Emerging;
    private double _wander;

    public Worm(int id, double x, double y, double angle, Difficulty difficulty) : base(id, x, y, FullHealth * MonsterSkill.Of(difficulty).Health)
    {
        Angle = _wander = angle;
        for (var i = 0; i < FirstLength; i++) _parts.Add(new MonsterPart(this, i == 0 ? HeadRadius : BodyRadius));
    }

    public override MonsterKind Kind => MonsterKind.Worm;
    public override MonsterReward Reward => new(Experience: 100, Score: 200, Coins: 50, PowerUp: true);
    public override IReadOnlyList<MonsterPart> Parts => _parts;

    protected override void Move(World world, MonsterSkill skill, double seconds, Random random)
    {
        _untilBite -= seconds;
        _wander += (random.NextDouble() - 0.5) * 3 * seconds;
        var prey = FindPrey(world, skill.Sight);
        double wanted;
        if (AwayFromBases(world, 170) is { } away) _wander = wanted = away;
        else if (prey is not null)
        {
            var (dx, dy) = Towards(world, prey.X, prey.Y);
            // After a bite it swings around before the next one.
            wanted = Math.Atan2(dy, dx) + (_untilBite > 0.4 && Age > Emerging ? 2.4 : 0);
        }
        else if (world.Rocks.Where(IsFood).MinBy(r => Distance(world, r.X, r.Y)) is { } food && Distance(world, food.X, food.Y) < FoodSight)
        {
            var (dx, dy) = Towards(world, food.X, food.Y);
            wanted = Math.Atan2(dy, dx);
        }
        else wanted = _wander;

        Turn(wanted, TurnRate * seconds);
        var winding = Angle + 0.45 * Math.Sin(Age * 6);
        Advance(world, winding, Speed * skill.Speed * (prey is null ? 0.6 : 1), seconds, HeadRadius);
        FollowHead(world);

        if (_untilBite <= 0 && world.Ships.FirstOrDefault(s => s.Solid && !world.UnderUmbrella(s) && Distance(world, s.X, s.Y) < HeadRadius + s.Radius) is { } bitten)
        {
            world.Bite(this, bitten, Bite * skill.Damage);
            _untilBite = BitePause;
        }
        foreach (var rock in world.Rocks.Where(r => IsFood(r) && Distance(world, r.X, r.Y) < HeadRadius + r.Radius).ToList())
        {
            rock.Eat();
            Grow();
        }
    }

    /// <summary>Huge rocks are too big a mouthful, and might have a friend inside.</summary>
    private static bool IsFood(Rock rock) => rock is { Alive: true, Size: > 0, ThrownBy: null, Hides: null };

    private void Grow()
    {
        if (_parts.Count >= MostLength) return;
        var tail = _parts[^1];
        _parts.Add(new MonsterPart(this, BodyRadius) { X = tail.X, Y = tail.Y });
        MaxHealth += GrowHealth;
        Health += GrowHealth;
    }

    /// <summary>Each part is pulled along by the one before it, like a rope.</summary>
    private void FollowHead(World world)
    {
        (_parts[0].X, _parts[0].Y) = (X, Y);
        for (var i = 1; i < _parts.Count; i++)
        {
            var (ahead, part) = (_parts[i - 1], _parts[i]);
            var (dx, dy) = (WrapMath.Delta(ahead.X, part.X, world.Width), WrapMath.Delta(ahead.Y, part.Y, world.Height));
            var distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance <= Spacing) continue;
            part.X = WrapMath.Wrap(ahead.X + dx / distance * Spacing, world.Width);
            part.Y = WrapMath.Wrap(ahead.Y + dy / distance * Spacing, world.Height);
        }
    }
}
