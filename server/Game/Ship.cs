namespace Asteroids.Server.Game;

/// <summary>
/// The controls held down right now. The game steers a ship only through this,
/// so an AI pilot can fill it in just as a player's browser does.
/// </summary>
public readonly record struct ShipInput(bool Left, bool Right, bool Thrust, bool Brake = false, bool Fire = false);

/// <summary>What sets one level of ship apart. Bigger ships last longer, but are slower to steer and easier to hit.</summary>
/// <param name="Health">Full health.</param>
/// <param name="Radius">Size in world units. Ships collide as circles.</param>
/// <param name="Acceleration">Units per second, per second.</param>
/// <param name="Braking">Units per second, per second.</param>
public sealed record ShipClass(double Health, double Radius, double Acceleration, double Braking)
{
    /// <summary>One per level. client/src/ships.ts holds the matching pictures.</summary>
    public static readonly ShipClass[] Levels =
    [
        new(Health: 100, Radius: 18, Acceleration: 420, Braking: 420), // Scout
        new(Health: 150, Radius: 22, Acceleration: 350, Braking: 340), // Fighter
        new(Health: 200, Radius: 27, Acceleration: 290, Braking: 270), // Cruiser
    ];
}

public sealed class Ship(int id, int color) : ITarget
{
    public const double TurnSpeed = 4.0;       // radians per second
    public const double Drag = 0.35;           // share of the speed lost per second, roughly
    public const double MaxSpeed = 520.0;      // units per second

    // A destroyed ship first stays away for a moment, then shows its new place as a ghost, and then starts protected.
    public const double RespawnSeconds = 3.0;  // the first two together
    public const double GhostSeconds = 2.0;
    public const double ProtectedSeconds = 3.0;

    public int Id { get; } = id;
    public int Color { get; set; } = color;
    public int Level { get; private set; }
    public ShipClass Class => ShipClass.Levels[Level];
    public double MaxHealth => Class.Health;
    public double Radius => Class.Radius;

    /// <summary>The controls held down now. A quick tap on fire is remembered until the next tick.</summary>
    public ShipInput Input
    {
        get;
        set
        {
            field = value;
            _wantsToFire |= value.Fire;
        }
    }

    private bool _wantsToFire;
    private double _reload;

    public double X { get; set; }
    public double Y { get; set; }
    public double VelocityX { get; set; }
    public double VelocityY { get; set; }

    /// <summary>Radians. 0 points right and, because y grows downwards, -π/2 points up.</summary>
    public double Angle { get; set; } = -Math.PI / 2;

    public double Health { get; private set; } = ShipClass.Levels[0].Health;

    /// <summary>Takes damage before the ship does. Nothing hands out shields yet; power-ups will.</summary>
    public double Shield { get; set; }

    public bool Alive => Health > 0;

    /// <summary>Seconds until a destroyed ship comes back.</summary>
    public double RespawnIn { get; private set; }

    /// <summary>Seconds left during which the ship can't be hurt, right after coming back.</summary>
    public double ProtectedFor { get; private set; }

    /// <summary>Changes the kind of ship. A damaged ship stays equally damaged, so switching never repairs it.</summary>
    public void SetLevel(int level)
    {
        if (level < 0 || level >= ShipClass.Levels.Length) return;
        var share = Health / MaxHealth;
        Level = level;
        Health = share * MaxHealth;
    }

    public void TakeDamage(double amount)
    {
        if (!Alive || ProtectedFor > 0) return;

        var absorbed = Math.Min(Shield, amount);
        Shield -= absorbed;
        Health = Math.Max(0, Health - (amount - absorbed));
        if (Alive) return;

        RespawnIn = RespawnSeconds;
        VelocityX = VelocityY = 0;
    }

    /// <summary>Destroyed, but already waiting at the place where it will come back.</summary>
    public bool Ghost { get; private set; }

    public bool Solid => Alive && ProtectedFor <= 0;

    /// <summary>Counts down while the ship is destroyed, and brings it back at the end.</summary>
    /// <param name="findPlace">Called once, to choose where it comes back.</param>
    public void WaitForRespawn(double seconds, Func<(double X, double Y)> findPlace)
    {
        RespawnIn -= seconds;
        if (!Ghost && RespawnIn <= GhostSeconds)
        {
            (X, Y) = findPlace();
            Angle = -Math.PI / 2;
            Ghost = true;
        }
        if (RespawnIn > 0) return;

        Ghost = false;
        (Health, Shield, RespawnIn, ProtectedFor) = (MaxHealth, 0, 0, ProtectedSeconds);
    }

    /// <summary>Keeps a ship protected a little longer, so that it never turns solid inside something.</summary>
    public void ExtendProtection(double seconds) => ProtectedFor = Math.Max(ProtectedFor, seconds);

    /// <summary>Returns a new shot if the ship is firing and has reloaded.</summary>
    public Shot? TryFire(double seconds, double worldWidth, double worldHeight)
    {
        _reload = Math.Max(0, _reload - seconds);
        var fires = Alive && _reload < 1e-9 && (_wantsToFire || Input.Fire);
        if (fires || !Alive) _wantsToFire = false;
        if (!fires) return null;

        _reload = Shot.ReloadSeconds;
        var (x, y) = (Math.Cos(Angle), Math.Sin(Angle));
        var nose = Class.Radius + 6;
        return new Shot(this,
            WrapMath.Wrap(X + x * nose, worldWidth), WrapMath.Wrap(Y + y * nose, worldHeight),
            VelocityX + x * Shot.Speed, VelocityY + y * Shot.Speed);
    }

    public void Step(double seconds, double worldWidth, double worldHeight)
    {
        ProtectedFor = Math.Max(0, ProtectedFor - seconds);

        if (Input.Left) Angle -= TurnSpeed * seconds;
        if (Input.Right) Angle += TurnSpeed * seconds;
        Angle = Math.IEEERemainder(Angle, 2 * Math.PI);

        if (Input.Thrust)
        {
            VelocityX += Math.Cos(Angle) * Class.Acceleration * seconds;
            VelocityY += Math.Sin(Angle) * Class.Acceleration * seconds;
        }

        var scale = Math.Exp(-Drag * seconds);
        var speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY) * scale;
        if (speed > MaxSpeed) scale *= MaxSpeed / speed;

        // The brakes work against the direction of travel, whichever way the ship points, and stop at standstill.
        if (Input.Brake && speed > 0) scale *= Math.Max(0, 1 - Class.Braking * seconds / Math.Min(speed, MaxSpeed));
        VelocityX *= scale;
        VelocityY *= scale;

        X = WrapMath.Wrap(X + VelocityX * seconds, worldWidth);
        Y = WrapMath.Wrap(Y + VelocityY * seconds, worldHeight);
    }
}
