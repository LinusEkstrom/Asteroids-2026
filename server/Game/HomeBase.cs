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
    public const double MaxShield = 1000; // what it starts with, so more can only be bought after damage
    public const double ShieldSold = 500;
    public const double HealSold = 600; // a fifth of its health
    private const double BuildSeconds = 30; // for one purchase of either
    private const double BuildPause = 3; // seconds after a hit

    public int Side { get; } = side;
    public double X { get; } = x;
    public double Y { get; } = y;
    public double Radius => Shield > 0 ? Size : Core;
    public bool Solid => true;

    public double Health { get; private set; } = MaxHealth;
    /// <summary>What Health is a share of.</summary>
    public double FullHealth { get; private set; } = MaxHealth;

    /// <summary>Makes an easy target for a tutorial.</summary>
    public void Weaken(double health) => (Health, FullHealth, Shield, Vulnerable) = (health, health, 0, true);
    public double Shield { get; private set; } = MaxShield;
    /// <summary>Health that has been paid for but not given back yet.</summary>
    public double Healing { get; private set; }
    /// <summary>Shield that has been paid for but not built yet. More can be bought meanwhile, and is built after it.</summary>
    public double ShieldComing { get; private set; }
    /// <summary>Whether it can be damaged now.</summary>
    public bool Vulnerable { get; set; }
    private double _sinceHit = double.MaxValue;
    private Ship? _attacker;
    public BaseGun Gun { get; } = new();
    public BaseDrones Drones => _drones ??= new(this);
    private BaseDrones? _drones;
    /// <summary>Color number of what its gun fires. The numbers after the colors of ships are for the teams.</summary>
    public int Color => World.MaxShips + Side;

    public void TakeDamage(double amount, Ship? by = null)
    {
        if (!Vulnerable || Health <= 0 || by?.Side == Side) return;
        amount = Math.Min(amount * (WeakFor > 0 ? 2 : 1), Shield + Health);
        var absorbed = Math.Min(Shield, amount);
        Shield -= absorbed;
        Health -= amount - absorbed;
        _sinceHit = 0;
        _attacker = by;
        if (by is null) return;
        by.DamageDone += amount;
        by.BaseDamage += amount;
    }

    /// <summary>Seconds of double damage from ships, after the opponents have beaten the Star Kraken.</summary>
    public double WeakFor { get; set; }

    /// <summary>Rocks come all the time, so they don't interrupt healing or building shield.</summary>
    public void TakeRock(double amount)
    {
        if (!Vulnerable) return;
        var absorbed = Math.Min(Shield, amount);
        Shield -= absorbed;
        Health = Math.Max(0, Health - (amount - absorbed));
    }

    /// <summary>Whether shots have just hit it.</summary>
    public bool UnderAttack => _sinceHit < 0.2;

    /// <summary>Whether healing and new shield wait until it is calm again.</summary>
    public bool WorkPaused => _sinceHit < BuildPause;

    public bool WasJustHitBy(Ship ship) => ship == _attacker && _sinceHit < BaseGun.AnswerSeconds;

    public bool HasRoomForShield => Shield + ShieldComing < MaxShield;
    public void StartShield() => ShieldComing = Math.Min(MaxShield - Shield, ShieldComing + ShieldSold);
    public void StartHealing() => Healing = Math.Min(HealSold, MaxHealth - Health);

    /// <summary>Heals and builds shield slowly, but not while it is being attacked.</summary>
    public void Step(double seconds)
    {
        _sinceHit += seconds;
        if (_sinceHit < BuildPause) return;

        var built = Math.Min(ShieldComing, ShieldSold / BuildSeconds * seconds);
        ShieldComing -= built;
        Shield = Math.Min(MaxShield, Shield + built);

        if (Healing <= 0) return;
        var healed = Math.Min(Healing, HealSold / BuildSeconds * seconds);
        Healing -= healed;
        Health = Math.Min(MaxHealth, Health + healed);
        if (Health >= MaxHealth) Healing = 0;
    }

    public void Reset()
    {
        (Health, Shield, Healing, ShieldComing, Vulnerable, _attacker, _sinceHit) = (MaxHealth, MaxShield, 0, 0, false, null, double.MaxValue);
        WeakFor = 0;
        FullHealth = MaxHealth;
        Gun.Reset();
        Drones.Reset();
    }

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

    /// <summary>Returns how fast the ship hit the base, or 0.</summary>
    public double KeepOut(Ship ship, double worldWidth, double worldHeight)
    {
        if (!ship.Alive || ship.Side == Side) return 0;
        if (PushOut(this, Size, ship.X, ship.Y, ship.VelocityX, ship.VelocityY, ship.Radius, worldWidth, worldHeight) is not { } moved) return 0;
        (ship.X, ship.Y, ship.VelocityX, ship.VelocityY, var speed) = moved;
        return speed;
    }

    /// <summary>Seconds until a rock hits the base if nothing stops it, or MaxValue if it will pass.</summary>
    public double HitsIn(Rock rock, double worldWidth, double worldHeight)
    {
        const double ahead = 30; // seconds
        return Collisions.FirstTouch(WrapMath.Delta(rock.X, X, worldWidth), WrapMath.Delta(rock.Y, Y, worldHeight),
            rock.VelocityX * ahead, rock.VelocityY * ahead, Size + rock.Radius) * ahead ?? double.MaxValue;
    }

    /// <summary>Returns how fast the rock hit the base, or 0.</summary>
    public double KeepOut(Rock rock, double worldWidth, double worldHeight)
    {
        if (PushOut(this, Size, rock.X, rock.Y, rock.VelocityX, rock.VelocityY, rock.Radius, worldWidth, worldHeight) is not { } moved) return 0;
        (rock.X, rock.Y, rock.VelocityX, rock.VelocityY, var speed) = moved;
        return speed;
    }

    /// <summary>Where something should be instead, how it moves on and how fast it hit, or null if it isn't touching the base or station in the middle.</summary>
    internal static (double X, double Y, double VelocityX, double VelocityY, double Speed)? PushOut(
        ITarget middle, double size, double x, double y, double velocityX, double velocityY, double radius, double worldWidth, double worldHeight)
    {
        var (dx, dy) = (WrapMath.Delta(middle.X, x, worldWidth), WrapMath.Delta(middle.Y, y, worldHeight));
        var distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance >= size + radius) return null;

        var (nx, ny) = distance > 0 ? (dx / distance, dy / distance) : (1.0, 0.0);
        var inwards = -(velocityX * nx + velocityY * ny);
        var push = inwards > 0 ? inwards * (1 + Bounciness) : 0;
        return (WrapMath.Wrap(middle.X + nx * (size + radius), worldWidth), WrapMath.Wrap(middle.Y + ny * (size + radius), worldHeight),
            velocityX + push * nx, velocityY + push * ny, Math.Max(0, inwards));
    }
}
