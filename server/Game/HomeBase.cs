namespace Asteroids.Server.Game;

/// <summary>
/// The home of one side. It stops shots, rocks and ships of the other side at its edge,
/// so nothing can hurt the ships inside. They can't fire from there either.
/// </summary>
public sealed class HomeBase(int side, double x, double y) : ITarget
{
    public const double Size = 130;
    private const double Bounciness = 0.6;

    public int Side { get; } = side;
    public double X { get; } = x;
    public double Y { get; } = y;
    public double Radius => Size;
    public bool Solid => true;
    public void TakeDamage(double amount, Ship? by = null) { }

    public bool Shelters(Ship ship, double worldWidth, double worldHeight)
    {
        var (dx, dy) = (WrapMath.Delta(X, ship.X, worldWidth), WrapMath.Delta(Y, ship.Y, worldHeight));
        return ship.Side == Side && dx * dx + dy * dy < Size * Size;
    }

    public void KeepOut(Ship ship, double worldWidth, double worldHeight)
    {
        if (!ship.Alive || ship.Side == Side) return;
        if (PushOut(ship.X, ship.Y, ship.VelocityX, ship.VelocityY, ship.Radius, worldWidth, worldHeight) is { } moved)
            (ship.X, ship.Y, ship.VelocityX, ship.VelocityY) = moved;
    }

    public void KeepOut(Rock rock, double worldWidth, double worldHeight)
    {
        if (PushOut(rock.X, rock.Y, rock.VelocityX, rock.VelocityY, rock.Radius, worldWidth, worldHeight) is { } moved)
            (rock.X, rock.Y, rock.VelocityX, rock.VelocityY) = moved;
    }

    /// <summary>Where something should be instead, and how it moves on, or null if it isn't touching the base.</summary>
    private (double X, double Y, double VelocityX, double VelocityY)? PushOut(
        double x, double y, double velocityX, double velocityY, double radius, double worldWidth, double worldHeight)
    {
        var (dx, dy) = (WrapMath.Delta(X, x, worldWidth), WrapMath.Delta(Y, y, worldHeight));
        var distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance >= Size + radius) return null;

        var (nx, ny) = distance > 0 ? (dx / distance, dy / distance) : (1.0, 0.0);
        var inwards = -(velocityX * nx + velocityY * ny);
        var push = inwards > 0 ? inwards * (1 + Bounciness) : 0;
        return (WrapMath.Wrap(X + nx * (Size + radius), worldWidth), WrapMath.Wrap(Y + ny * (Size + radius), worldHeight),
            velocityX + push * nx, velocityY + push * ny);
    }
}
