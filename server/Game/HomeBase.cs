namespace Asteroids.Server.Game;

/// <summary>
/// The home of one side. It stops shots, rocks and ships of the other side at its edge,
/// so nothing can hurt the ships inside. They can't fire from there either.
/// In a match the base itself can be damaged: first the shield, which is the outer ring, and then the middle.
/// </summary>
public sealed class HomeBase(int side, double x, double y) : ITarget
{
    public const double Size = 130;
    /// <summary>What shots hit when the shield is gone. Ships and rocks still can't get in.</summary>
    public const double Core = 76;
    private const double Bounciness = 0.6;

    public const double MaxHealth = 3000;
    public const double StartShield = 1000;
    public const double MaxShield = 2000;
    public const double ShieldSold = 500;
    public const double HealSold = 600; // a fifth of its health
    private const double HealPerSecond = HealSold / 30;
    private const double HealPause = 3; // seconds after a hit

    public int Side { get; } = side;
    public double X { get; } = x;
    public double Y { get; } = y;
    public double Radius => Shield > 0 ? Size : Core;
    public bool Solid => true;

    public double Health { get; private set; } = MaxHealth;
    public double Shield { get; private set; } = StartShield;
    /// <summary>Health that has been paid for but not given back yet.</summary>
    public double Healing { get; private set; }
    /// <summary>Whether it can be damaged now.</summary>
    public bool Vulnerable { get; set; }
    private double _sinceHit;

    public void TakeDamage(double amount, Ship? by = null)
    {
        if (!Vulnerable || Health <= 0 || by?.Side == Side) return;
        amount = Math.Min(amount, Shield + Health);
        var absorbed = Math.Min(Shield, amount);
        Shield -= absorbed;
        Health -= amount - absorbed;
        _sinceHit = 0;
        if (by is not null) by.DamageDone += amount;
    }

    public void AddShield() => Shield = Math.Min(MaxShield, Shield + ShieldSold);
    public void StartHealing() => Healing = Math.Min(HealSold, MaxHealth - Health);

    /// <summary>Heals slowly, but not while it is being attacked.</summary>
    public void Step(double seconds)
    {
        _sinceHit += seconds;
        if (Healing <= 0 || _sinceHit < HealPause) return;
        var healed = Math.Min(Healing, HealPerSecond * seconds);
        Healing -= healed;
        Health = Math.Min(MaxHealth, Health + healed);
        if (Health >= MaxHealth) Healing = 0;
    }

    public void Reset() => (Health, Shield, Healing, Vulnerable) = (MaxHealth, StartShield, 0, false);

    /// <summary>Keeps a ship of its own side inside.</summary>
    public void KeepIn(Ship ship, double worldWidth, double worldHeight)
    {
        var (dx, dy) = (WrapMath.Delta(X, ship.X, worldWidth), WrapMath.Delta(Y, ship.Y, worldHeight));
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var most = Size - ship.Radius;
        if (!ship.Alive || ship.Side != Side || distance <= most) return;
        (ship.X, ship.Y) = (WrapMath.Wrap(X + dx / distance * most, worldWidth), WrapMath.Wrap(Y + dy / distance * most, worldHeight));
        (ship.VelocityX, ship.VelocityY) = (0, 0);
    }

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

    /// <summary>Returns whether the rock hit the base.</summary>
    public bool KeepOut(Rock rock, double worldWidth, double worldHeight)
    {
        if (PushOut(rock.X, rock.Y, rock.VelocityX, rock.VelocityY, rock.Radius, worldWidth, worldHeight) is not { } moved) return false;
        var hit = moved.VelocityX != rock.VelocityX || moved.VelocityY != rock.VelocityY;
        (rock.X, rock.Y, rock.VelocityX, rock.VelocityY) = moved;
        return hit;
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
