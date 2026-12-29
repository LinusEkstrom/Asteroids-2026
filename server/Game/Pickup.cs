namespace Asteroids.Server.Game;

public enum PickupKind { Coin, Heavy, ShortLaser, LongLaser, ClusterBomb, Shield, Repair }

/// <summary>A coin or power-up drifting in space, for the first ship that flies over it.</summary>
/// <param name="value">What a coin is worth.</param>
public sealed class Pickup(int id, PickupKind kind, int value, double x, double y, double velocityX, double velocityY)
{
    public const double Lifetime = 20.0; // seconds
    public const double Radius = 16.0;

    public int Id { get; } = id;
    public PickupKind Kind { get; } = kind;
    public int Value { get; } = value;
    public double X { get; private set; } = x;
    public double Y { get; private set; } = y;
    public double VelocityX { get; } = velocityX;
    public double VelocityY { get; } = velocityY;
    public double Age { get; private set; }

    public void Step(double seconds, double worldWidth, double worldHeight)
    {
        X = WrapMath.Wrap(X + VelocityX * seconds, worldWidth);
        Y = WrapMath.Wrap(Y + VelocityY * seconds, worldHeight);
        Age += seconds;
    }

    public void GiveTo(Ship ship)
    {
        switch (Kind)
        {
            case PickupKind.Coin: ship.Coins += Value; break;
            case PickupKind.Heavy: ship.AddAmmunition(Weapon.Heavy); break;
            case PickupKind.ShortLaser: ship.AddAmmunition(Weapon.ShortLaser); break;
            case PickupKind.LongLaser: ship.AddAmmunition(Weapon.LongLaser); break;
            case PickupKind.ClusterBomb: ship.AddAmmunition(Weapon.ClusterBomb); break;
            case PickupKind.Shield: ship.AddShield(); break;
            case PickupKind.Repair: ship.Repair(); break;
        }
    }

    /// <summary>Decides what a broken rock leaves behind.</summary>
    public static IEnumerable<(PickupKind Kind, int Value)> Drops(RockSize size, Random random)
    {
        if (random.NextDouble() < size.CoinChance)
        {
            var luck = random.NextDouble();
            yield return (PickupKind.Coin, luck < size.Coin25Chance ? 25 : luck < size.Coin25Chance + size.Coin10Chance ? 10 : 5);
        }
        if (random.NextDouble() < size.PowerUpChance)
            yield return (PowerUps[random.Next(PowerUps.Length)], 0);
    }

    // Listed twice means twice as likely.
    private static readonly PickupKind[] PowerUps =
    [
        PickupKind.Heavy, PickupKind.Heavy, PickupKind.ShortLaser, PickupKind.ShortLaser, PickupKind.LongLaser,
        PickupKind.ClusterBomb, PickupKind.Shield, PickupKind.Shield, PickupKind.Repair, PickupKind.Repair,
    ];
}
