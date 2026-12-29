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

public sealed class Ship(int id, int color, int side = 0) : ITarget
{
    public const double TurnSpeed = 4.0;       // radians per second
    public const double Drag = 0.35;           // share of the speed lost per second, roughly
    public const double MaxSpeed = 520.0;      // units per second

    // A destroyed ship first stays away for a moment, then shows its new place as a ghost, and then starts protected.
    public const double RespawnSeconds = 3.0;  // the first two together
    public const double GhostSeconds = 2.0;
    public const double ProtectedSeconds = 3.0;

    public const int Points = 250;             // score for destroying a ship
    public const double ShieldPerPowerUp = 50;
    public const double MaxShield = 100;

    public int Id { get; } = id;
    /// <summary>Its team, which is also the half of the world where it starts and comes back: 0 is left and 1 is right.</summary>
    public int Side { get; private set; } = side;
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

    /// <summary>Takes damage before the ship does. Comes from power-ups.</summary>
    public double Shield { get; set; }

    /// <summary>Only goes up, and decides who did best. Coins are for spending.</summary>
    public int Score { get; set; }
    public int Coins { get; set; }

    public Weapon Weapon { get; private set; }

    /// <summary>What is left for each weapon. The basic gun, the first one, never runs out.</summary>
    public IReadOnlyList<int> Ammunition => _ammunition;
    private readonly int[] _ammunition = new int[WeaponClass.Count];

    /// <summary>Switches weapon, unless that one is empty.</summary>
    public void SelectWeapon(Weapon weapon)
    {
        if (weapon == Weapon.Basic || (Enum.IsDefined(weapon) && _ammunition[(int)weapon] > 0)) Weapon = weapon;
    }

    public void AddAmmunition(Weapon weapon) => _ammunition[(int)weapon] += WeaponClass.Of(weapon).Ammunition;
    public void AddShield() => Shield = Math.Min(MaxShield, Shield + ShieldPerPowerUp);
    public void Repair() => Health = MaxHealth;

    public bool Alive => Health > 0;

    /// <summary>Seconds until a destroyed ship comes back.</summary>
    public double RespawnIn { get; private set; }

    /// <summary>Seconds left during which the ship can't be hurt, right after coming back.</summary>
    public double ProtectedFor { get; private set; }

    private readonly HashSet<int> _owned = [0];
    public bool Owns(int level) => _owned.Contains(level);
    public void AddShip(int level) => _owned.Add(level);
    public IEnumerable<int> Owned => _owned.Order();

    /// <summary>Changes the kind of ship. A damaged ship stays equally damaged, so switching never repairs it.</summary>
    public void SetLevel(int level)
    {
        if (level < 0 || level >= ShipClass.Levels.Length) return;
        var share = Health / MaxHealth;
        Level = level;
        Health = share * MaxHealth;
    }

    public void TakeDamage(double amount, Ship? by = null)
    {
        if (!Alive || ProtectedFor > 0) return;

        var absorbed = Math.Min(Shield, amount);
        Shield -= absorbed;
        Health = Math.Max(0, Health - (amount - absorbed));
        if (Alive) return;

        RespawnIn = RespawnSeconds;
        _healthOnReturn = null;
        Shield = 0;
        VelocityX = VelocityY = 0;
        JustDestroyed = true;
        // The extra weapons are lost with the ship.
        Array.Clear(_ammunition);
        Weapon = Weapon.Basic;
        if (by is not null && by != this) by.Score += Points;
    }

    /// <summary>Set until the world has dealt with it.</summary>
    public bool JustDestroyed { get; set; }

    /// <summary>Destroyed, but already waiting at the place where it will come back.</summary>
    public bool Ghost { get; private set; }

    public bool Solid => Alive && ProtectedFor <= 0 && !InBase;

    /// <summary>Safe inside the home base of its own side.</summary>
    public bool InBase { get; set; }

    public bool CanShop => Alive && InBase && VelocityX * VelocityX + VelocityY * VelocityY <= Shop.MaxSpeed * Shop.MaxSpeed;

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
        (Health, RespawnIn, ProtectedFor) = ((_healthOnReturn ?? 1) * MaxHealth, 0, ProtectedSeconds);
        _healthOnReturn = null;
    }

    /// <summary>What share of its health a ship that changed team still has. Null after being destroyed: then it is as good as new.</summary>
    private double? _healthOnReturn;

    /// <summary>Changes team. The ship waits as a ghost in the other half, and keeps what it has, damage included.</summary>
    public void ChangeSide(int side)
    {
        if (side == Side || side is not (0 or 1)) return;
        Side = side;
        if (Alive)
        {
            _healthOnReturn = Health / MaxHealth;
            Health = 0;
            VelocityX = VelocityY = 0;
            RespawnIn = GhostSeconds;
        }
        else if (Ghost)
        {
            // It was already waiting in the wrong half, so find a new place.
            Ghost = false;
            RespawnIn = GhostSeconds;
        }
    }

    /// <summary>Keeps a ship protected a little longer, so that it never turns solid inside something.</summary>
    public void ExtendProtection(double seconds) => ProtectedFor = Math.Max(ProtectedFor, seconds);

    /// <summary>Returns the weapon that goes off now, or null if the ship isn't firing, hasn't reloaded or is in its base.</summary>
    public Weapon? TryFire(double seconds)
    {
        _reload = Math.Max(0, _reload - seconds);
        var fires = Alive && !InBase && _reload < 1e-9 && (_wantsToFire || Input.Fire);
        if (fires || !Alive || InBase) _wantsToFire = false;
        if (!fires) return null;

        var fired = Weapon;
        _reload = WeaponClass.Of(fired).ReloadSeconds;
        if (fired != Weapon.Basic && --_ammunition[(int)fired] == 0) Weapon = Weapon.Basic;
        return fired;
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
