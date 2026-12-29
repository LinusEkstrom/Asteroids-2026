namespace Asteroids.Server.Game;

public enum PickupKind { Coin, Heavy, ShortLaser, LongLaser, ClusterBomb, Shield, Repair }

/// <summary>A coin or power-up drifting in space, for the first ship that flies over it.</summary>
/// <param name="value">What a coin is worth, or how much shield or health it gives.</param>
public sealed class Pickup(int id, PickupKind kind, int value, double x, double y, double velocityX, double velocityY)
{
    public const double Lifetime = 20.0; // seconds
    public const double Radius = 16.0;

    public int Id { get; } = id;
    public PickupKind Kind { get; } = kind;
    public int Value { get; } = value;
    public double X { get; private set; } = x;
    public double Y { get; private set; } = y;
    public double VelocityX { get; private set; } = velocityX;
    public double VelocityY { get; private set; } = velocityY;
    public double Age { get; private set; }
    /// <summary>A monster swallowed it.</summary>
    public bool Taken { get; set; }

    private Ship? _pulledBy;
    private double _pulledFor;

    /// <summary>Makes it fly to a ship for a while.</summary>
    public void PullTo(Ship ship) => (_pulledBy, _pulledFor) = (ship, HeroClass.PullSeconds);

    public void Step(double seconds, double worldWidth, double worldHeight)
    {
        if (_pulledBy is { } ship)
        {
            _pulledFor -= seconds;
            var (dx, dy) = (WrapMath.Delta(X, ship.X, worldWidth), WrapMath.Delta(Y, ship.Y, worldHeight));
            var distance = Math.Sqrt(dx * dx + dy * dy);
            // Straight to the ship, but not past it.
            var speed = Math.Min(HeroClass.PullSpeed, distance / seconds);
            (VelocityX, VelocityY) = distance > 0 ? (dx / distance * speed, dy / distance * speed) : (0, 0);
            if (_pulledFor <= 0 || !ship.Alive || !IsUsefulTo(ship)) (_pulledBy, VelocityX, VelocityY) = (null, 0, 0);
        }
        X = WrapMath.Wrap(X + VelocityX * seconds, worldWidth);
        Y = WrapMath.Wrap(Y + VelocityY * seconds, worldHeight);
        Age += seconds;
    }

    /// <summary>Returns false when the ship has no use for it and no room to save it. Then it stays for someone else.</summary>
    public bool GiveTo(Ship ship)
    {
        switch (Kind)
        {
            case PickupKind.Coin: ship.Coins += (int)Math.Round(Value * HeroClass.Of(ship.Hero).Coins); break;
            case PickupKind.Heavy: ship.AddAmmunition(Weapon.Heavy); break;
            case PickupKind.ShortLaser: ship.AddAmmunition(Weapon.ShortLaser); break;
            case PickupKind.LongLaser: ship.AddAmmunition(Weapon.LongLaser); break;
            case PickupKind.ClusterBomb: ship.AddAmmunition(Weapon.ClusterBomb); break;
            default: return ship.TakeOrSave(Kind, Value);
        }
        return true;
    }

    /// <summary>Whether GiveTo would do anything.</summary>
    public bool IsUsefulTo(Ship ship) => Kind switch
    {
        PickupKind.Shield => ship.Shield < Ship.MaxShield || ship.SavedShield.Count < Ship.MaxSaved,
        PickupKind.Repair => ship.Health < ship.MaxHealth || ship.SavedHealth.Count < Ship.MaxSaved,
        _ => true,
    };

    /// <summary>Decides what a broken rock leaves behind. The later the wave, the better the power-ups.</summary>
    public static IEnumerable<(PickupKind Kind, int Value)> Drops(RockSize size, Random random, int wave = 1)
    {
        if (random.NextDouble() < size.CoinChance)
        {
            var luck = random.NextDouble();
            yield return (PickupKind.Coin, luck < size.Coin25Chance ? 25 : luck < size.Coin25Chance + size.Coin10Chance ? 10 : 5);
        }
        if (random.NextDouble() < size.PowerUpChance)
        {
            yield return PowerUp(random, wave);
        }
    }

    /// <summary>A power-up that suits the wave.</summary>
    public static (PickupKind Kind, int Value) PowerUp(Random random, int wave)
    {
        var kind = Pick(PowerUps, random, wave);
        return (kind, kind is PickupKind.Shield or PickupKind.Repair ? Pick(Amounts, random, wave) : 0);
    }

    /// <summary>The wave from which drops don't get any better.</summary>
    private const int BestWave = 9;

    // How likely each is, compared to the others, in the first wave and from BestWave on. It changes evenly in between.
    private static readonly (PickupKind Kind, double First, double Best)[] PowerUps =
    [
        (PickupKind.Heavy, 4, 1), (PickupKind.ShortLaser, 2, 2), (PickupKind.LongLaser, 0, 3), (PickupKind.ClusterBomb, 0, 2),
        (PickupKind.Shield, 2, 3), (PickupKind.Repair, 2, 3),
    ];

    /// <summary>How much shield or health a pickup gives.</summary>
    private static readonly (int Amount, double First, double Best)[] Amounts = [(25, 10, 2), (50, 0, 4), (100, 0, 4)];

    private static T Pick<T>((T Thing, double First, double Best)[] choices, Random random, int wave)
    {
        var late = Math.Clamp((wave - 1.0) / (BestWave - 1), 0, 1);
        double Weight((T, double First, double Best) choice) => choice.First + (choice.Best - choice.First) * late;
        var left = random.NextDouble() * choices.Sum(Weight);
        foreach (var choice in choices)
        {
            left -= Weight(choice);
            if (left < 0) return choice.Thing;
        }
        return choices[0].Thing;
    }
}
