namespace Asteroids.Server.Game;

/// <param name="Hits">Ordinary shots needed to break it.</param>
/// <param name="ShipDamage">Health a ship loses by crashing into it.</param>
/// <param name="MinSpeed">Slowest drift, in units per second.</param>
/// <param name="MaxSpeed">Fastest drift, in units per second.</param>
/// <param name="Points">Score for breaking it.</param>
/// <param name="CoinChance">How often it leaves a coin, from 0 to 1.</param>
/// <param name="Coin25Chance">How often that coin is worth 25.</param>
/// <param name="Coin10Chance">How often that coin is worth 10. The rest are worth 5.</param>
/// <param name="PowerUpChance">How often it leaves a power-up.</param>
public sealed record RockSize(double Radius, int Hits, double ShipDamage, double MinSpeed, double MaxSpeed, int Points,
    double CoinChance, double Coin25Chance, double Coin10Chance, double PowerUpChance)
{
    /// <summary>From huge to tiny. Each breaks into two of the next.</summary>
    public static readonly RockSize[] All =
    [
        new(Radius: 60, Hits: 4, ShipDamage: 60, MinSpeed: 25, MaxSpeed: 60, Points: 20,
            CoinChance: 1.0, Coin25Chance: 0.3, Coin10Chance: 0.5, PowerUpChance: 0.10),
        new(Radius: 35, Hits: 2, ShipDamage: 40, MinSpeed: 45, MaxSpeed: 100, Points: 50,
            CoinChance: 0.6, Coin25Chance: 0.1, Coin10Chance: 0.4, PowerUpChance: 0.06),
        new(Radius: 18, Hits: 1, ShipDamage: 20, MinSpeed: 70, MaxSpeed: 140, Points: 100,
            CoinChance: 0.4, Coin25Chance: 0.03, Coin10Chance: 0.27, PowerUpChance: 0.04),
        new(Radius: 9, Hits: 1, ShipDamage: 10, MinSpeed: 90, MaxSpeed: 180, Points: 200,
            CoinChance: 0.25, Coin25Chance: 0, Coin10Chance: 0.15, PowerUpChance: 0.02),
    ];
}

/// <summary>A rock that drifts in a straight line until something breaks it.</summary>
public sealed class Rock(int id, int size, double x, double y, double velocityX, double velocityY) : ITarget
{
    public int Id { get; } = id;
    /// <summary>Position in RockSize.All: 0 is huge and 3 is tiny.</summary>
    public int Size { get; } = size;
    public RockSize Class => RockSize.All[Size];
    public double X { get; set; } = x;
    public double Y { get; set; } = y;
    public double VelocityX { get; set; } = velocityX;
    public double VelocityY { get; set; } = velocityY;
    public double Age { get; private set; }
    public double Health { get; private set; } = RockSize.All[size].Hits * Shot.Damage;
    public double Radius => Class.Radius;
    public bool Alive => Health > 0;
    public bool Solid => Alive;

    /// <summary>Whose shot broke it, if it was a shot.</summary>
    public Ship? BrokenBy { get; private set; }

    /// <summary>The ship that threw it, while it still flies fast enough to do harm.</summary>
    public Ship? ThrownBy { get; private set; }
    private double _thrownFor;

    /// <summary>What it takes from whoever it hits then.</summary>
    public double ThrownDamage { get; private set; }
    /// <summary>From a rock shower. It is gone after the flight, and leaves nothing.</summary>
    public bool Passing { get; init; }

    /// <summary>The monster that comes out when it breaks, if there is one inside.</summary>
    public MonsterKind? Hides { get; set; }
    /// <summary>A worm swallowed it, so it is gone without pieces or drops, and gives points only to its friend.</summary>
    public bool Eaten { get; private set; }
    public void Eat(Ship? friend = null) => (Eaten, Health, BrokenBy) = (true, 0, friend);

    public void Throw(Ship by, double velocityX, double velocityY, double damage = HeroClass.ThrowDamage)
    {
        ThrownDamage = damage;
        (ThrownBy, _thrownFor) = (by, HeroClass.ThrowSeconds);
        (VelocityX, VelocityY) = (velocityX, velocityY);
    }

    /// <summary>Slows down to an ordinary drift.</summary>
    public void Calm()
    {
        ThrownBy = null;
        var speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
        if (speed <= Class.MaxSpeed) return;
        VelocityX *= Class.MaxSpeed / speed;
        VelocityY *= Class.MaxSpeed / speed;
    }

    public void TakeDamage(double amount, Ship? by = null)
    {
        if (!Alive) return;
        Health -= amount;
        if (!Alive) BrokenBy = by;
    }

    public void Step(double seconds, double worldWidth, double worldHeight)
    {
        X = WrapMath.Wrap(X + VelocityX * seconds, worldWidth);
        Y = WrapMath.Wrap(Y + VelocityY * seconds, worldHeight);
        Age += seconds;
        if (ThrownBy is not null && (_thrownFor -= seconds) <= 0)
        {
            Calm();
            if (Passing) Health = 0;
        }
    }

    /// <summary>The two smaller rocks that fly apart when this one breaks. A tiny rock leaves nothing.</summary>
    public IEnumerable<Rock> Split(Func<int> nextId, Random random, double worldWidth, double worldHeight)
    {
        if (Size + 1 >= RockSize.All.Length) yield break;
        if (ThrownBy is not null) Calm();

        var next = RockSize.All[Size + 1];
        var direction = random.NextDouble() * 2 * Math.PI;
        foreach (var side in new[] { 0, Math.PI })
        {
            var angle = direction + side + (random.NextDouble() - 0.5) * 0.8;
            var speed = next.MinSpeed + random.NextDouble() * (next.MaxSpeed - next.MinSpeed);
            yield return new Rock(nextId(), Size + 1,
                WrapMath.Wrap(X + Math.Cos(angle) * next.Radius, worldWidth),
                WrapMath.Wrap(Y + Math.Sin(angle) * next.Radius, worldHeight),
                // Some of the old drift stays, so the pieces seem to come from the same rock.
                VelocityX * 0.5 + Math.Cos(angle) * speed,
                VelocityY * 0.5 + Math.Sin(angle) * speed);
        }
    }
}
