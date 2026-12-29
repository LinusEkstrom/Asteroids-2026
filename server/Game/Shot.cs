namespace Asteroids.Server.Game;

/// <summary>A shot in flight. It keeps its speed and direction until it hits something or burns out.</summary>
public sealed class Shot(Ship owner, double x, double y, double velocityX, double velocityY)
{
    public const double Speed = 750.0;       // units per second, on top of the ship's own speed
    public const double Lifetime = 1.0;      // seconds
    public const double Damage = 10.0;
    public const double Radius = 4.0;
    public const double ReloadSeconds = 0.2;

    public Ship Owner { get; } = owner;
    /// <summary>Kept here so that a shot doesn't change when its owner picks another color.</summary>
    public int Color { get; } = owner.Color;
    public double X { get; private set; } = x;
    public double Y { get; private set; } = y;
    public double VelocityX { get; } = velocityX;
    public double VelocityY { get; } = velocityY;
    public double Age { get; private set; }

    /// <summary>Moves the shot. Returns false when it hit something or burnt out, and should be removed.</summary>
    public bool Step(double seconds, IEnumerable<ITarget> targets, double worldWidth, double worldHeight)
    {
        var (moveX, moveY) = (VelocityX * seconds, VelocityY * seconds);
        ITarget? hit = null;
        var first = double.MaxValue;
        foreach (var target in targets)
        {
            if (target == Owner || !target.Alive) continue;
            // Check the whole path of this tick, because a fast shot could otherwise jump past its target.
            var along = Collisions.FirstTouch(
                WrapMath.Delta(X, target.X, worldWidth), WrapMath.Delta(Y, target.Y, worldHeight),
                moveX, moveY, target.Radius + Radius);
            if (along is { } distance && distance < first) (hit, first) = (target, distance);
        }

        X = WrapMath.Wrap(X + moveX, worldWidth);
        Y = WrapMath.Wrap(Y + moveY, worldHeight);
        Age += seconds;
        hit?.TakeDamage(Damage);
        return hit is null && Age < Lifetime;
    }
}
