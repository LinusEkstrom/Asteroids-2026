namespace Asteroids.Server.Game;

public enum PickupKind { Coin, Heavy, Laser, HomingMissile, ClusterBomb, Shield, Repair }

/// <summary>How much help a player wants: picking things up from farther away, healing slowly, and losing fewer coins.</summary>
public enum HelpLevel { None, Some, Lots }

/// <summary>How good a power-up is.</summary>
public enum DropLevel { Common, Good, Rare }

/// <summary>A coin or power-up drifting in space, for the first ship that flies over it.</summary>
/// <param name="value">What a coin is worth, or how much shield or health it gives.</param>
public sealed class Pickup(int id, PickupKind kind, int value, double x, double y, double velocityX, double velocityY)
{
    public const double Lifetime = 20.0; // seconds
    /// <summary>Waits until somebody takes it.</summary>
    public bool Stays { get; init; }
    public const double Radius = 16.0;

    /// <summary>How far outside a ship it can be and still be picked up, for each difficulty. Easy games are more generous.</summary>
    private static readonly double[] Reach = [40, 28, Radius, Radius, Radius];
    /// <summary>What is added for a player who wants help, by how much.</summary>
    private static readonly double[] HelpReach = [0, 24, 60];
    /// <summary>The most help that a player can have. Games on the hardest level are the same for everyone.</summary>
    private static readonly HelpLevel[] Most = [HelpLevel.Lots, HelpLevel.Lots, HelpLevel.Some, HelpLevel.Some, HelpLevel.None];
    /// <summary>How many eighths of its coins a destroyed ship loses, for each level of help.</summary>
    private static readonly int[] LostEighths = [4, 3, 2];
    public static int CoinsLost(int coins, HelpLevel help) => (int)((long)coins * LostEighths[(int)help] / 8);
    public static HelpLevel MostHelp(Difficulty difficulty) => Most[(int)difficulty];
    public static double ReachOf(Difficulty difficulty, HelpLevel help) => Reach[(int)difficulty] + HelpReach[(int)help];

    public int Id { get; } = id;
    public PickupKind Kind { get; } = kind;
    public int Value { get; } = value;
    public DropLevel Level { get; } = kind switch
    {
        PickupKind.Laser => DropLevel.Good,
        PickupKind.ClusterBomb => DropLevel.Rare,
        PickupKind.Shield or PickupKind.Repair => value >= 100 ? DropLevel.Rare : value >= 50 ? DropLevel.Good : DropLevel.Common,
        _ => DropLevel.Common,
    };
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

    /// <summary>Changes its speed a little, unless a ship pulls it.</summary>
    public void Drag(double velocityX, double velocityY)
    {
        if (_pulledBy is null) (VelocityX, VelocityY) = (VelocityX + velocityX, VelocityY + velocityY);
    }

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
        Age = Stays ? Math.Min(Age + seconds, Lifetime / 2) : Age + seconds;
    }

    /// <summary>Returns false when the ship has no use for it and no room to save it. Then it stays for someone else.</summary>
    public bool GiveTo(Ship ship)
    {
        switch (Kind)
        {
            case PickupKind.Coin:
                var worth = (int)Math.Round(Value * HeroClass.Of(ship.Hero).Coins);
                ship.Coins += worth;
                ship.CoinsFound += worth;
                break;
            case PickupKind.Heavy: ship.AddAmmunition(Weapon.Heavy); break;
            case PickupKind.Laser: ship.AddAmmunition(Weapon.Laser); break;
            case PickupKind.HomingMissile when ship.RoomFor(Weapon.HomingMissile) <= 0: return false;
            case PickupKind.HomingMissile: ship.AddAmmunition(Weapon.HomingMissile); break;
            case PickupKind.ClusterBomb: ship.AddAmmunition(Weapon.ClusterBomb); break;
            default: return ship.TakeOrSave(Kind, Value);
        }
        return true;
    }

    /// <summary>Whether GiveTo would do anything.</summary>
    public bool IsUsefulTo(Ship ship) => Kind switch
    {
        PickupKind.HomingMissile => ship.RoomFor(Weapon.HomingMissile) > 0,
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
    private static (PickupKind Kind, int Value) PowerUp(Random random, int wave) => PowerUp(random, Pick(Levels, random, wave));

    /// <summary>Any power-up of a level.</summary>
    public static (PickupKind Kind, int Value) PowerUp(Random random, DropLevel level) => Pick(PowerUps[(int)level], random, 1);

    /// <summary>What a monster leaves, one for each level. No two are the same as long as there are others of that level.</summary>
    public static IEnumerable<(PickupKind Kind, int Value)> Loot(IEnumerable<DropLevel> levels, Random random)
    {
        var left = PowerUps.Select(all => all.ToList()).ToArray();
        foreach (var level in levels)
        {
            var choices = left[(int)level];
            if (choices.Count == 0) choices.AddRange(PowerUps[(int)level]);
            var chosen = Pick([.. choices], random, 1);
            choices.RemoveAll(c => c.Thing == chosen);
            yield return chosen;
        }
    }

    /// <summary>The wave from which drops don't get any better.</summary>
    private const int BestWave = 9;

    // How likely each level is, compared to the others, in the first wave and from BestWave on. It changes evenly in between.
    private static readonly (DropLevel Thing, double First, double Best)[] Levels = [(DropLevel.Common, 1, 0.3), (DropLevel.Good, 0, 0.4), (DropLevel.Rare, 0, 0.3)];

    // What each level has, and how likely it is.
    private static readonly ((PickupKind Kind, int Value) Thing, double First, double Best)[][] PowerUps =
    [
        [((PickupKind.Heavy, 0), 3, 3), ((PickupKind.HomingMissile, 0), 2, 2), ((PickupKind.Shield, 25), 2, 2), ((PickupKind.Repair, 25), 2, 2)],
        [((PickupKind.Laser, 0), 2, 2), ((PickupKind.Shield, 50), 1, 1), ((PickupKind.Repair, 50), 1, 1)],
        [((PickupKind.ClusterBomb, 0), 2, 2), ((PickupKind.Shield, 100), 1, 1), ((PickupKind.Repair, 100), 1, 1)],
    ];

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
