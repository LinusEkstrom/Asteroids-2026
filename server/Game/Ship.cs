namespace Asteroids.Server.Game;

/// <summary>
/// The controls held down right now. The game steers a ship only through this,
/// so an AI pilot can fill it in just as a player's browser does.
/// </summary>
/// <param name="Aim">Where a joystick points, in radians. The ship turns there, and Left and Right do nothing. Null for keys.</param>
/// <param name="Push">How far out the joystick is while it thrusts, from 0 to 1: the share of its top speed that the ship keeps.</param>
public readonly record struct ShipInput(bool Left, bool Right, bool Thrust, bool Brake = false, bool Fire = false, double? Aim = null, double Push = 1)
{
    /// <summary>With a joystick a ship first turns roughly the right way, and thrusts then. In radians.</summary>
    public const double Facing = 1;

    /// <summary>What a browser sent, without numbers that would upset the flying.</summary>
    public static ShipInput From(bool left, bool right, bool thrust, bool brake, bool fire, double? aim, double? push) => new(left, right, thrust, brake, fire,
        aim is { } a && double.IsFinite(a) ? Math.IEEERemainder(a, 2 * Math.PI) : null, push is { } p && double.IsFinite(p) ? Math.Clamp(p, 0, 1) : 1);
}

/// <summary>What sets one level of ship apart. Bigger ships last longer, but are slower to steer and easier to hit.</summary>
/// <param name="Health">Full health.</param>
/// <param name="Radius">Size in world units. Ships collide as circles.</param>
/// <param name="Acceleration">Units per second, per second.</param>
/// <param name="Braking">Units per second, per second.</param>
/// <param name="Price">In coins, for the upgrade from the level before.</param>
public sealed record ShipClass(double Health, double Radius, double Acceleration, double Braking, int Price)
{
    /// <summary>One per level. client/src/ships.ts holds the matching pictures.</summary>
    public static readonly ShipClass[] Levels =
    [
        new(Health: 100, Radius: 18, Acceleration: 420, Braking: 420, Price: 0), // Scout
        new(Health: 150, Radius: 22, Acceleration: 350, Braking: 340, Price: 150), // Fighter
        new(Health: 200, Radius: 27, Acceleration: 290, Braking: 270, Price: 250), // Cruiser
    ];
}

public sealed class Ship(int id, int color, int side = 0) : ITarget
{
    public const double TurnSpeed = 4.0;       // radians per second
    public const double Drag = 0.35;           // share of the speed lost per second, roughly
    public const double BaseDrag = 1.75;       // the same inside a ship's own base, which slows it down by itself
    private const double BaseBraking = 15;     // units per second squared, so that it comes to a full stop there
    public const double MaxSpeed = 520.0;      // units per second

    public const double RespawnSeconds = 2.0;    // until a destroyed ship is back in its base
    public const double ProtectedSeconds = 3.0;  // after it has left the base again

    public const int Points = 250;             // score for destroying a ship
    public const double MaxShield = 100;

    public int Id { get; } = id;
    /// <summary>Its team: 0 has its base in the left half of the world, and 1 in the right half.</summary>
    public int Side { get; set; } = side;
    public int? Team => Side;
    public int Color { get; set; } = color;
    /// <summary>The player's nickname, or empty.</summary>
    public string Name { get; set; } = "";
    /// <summary>See World.SetHero.</summary>
    public Hero Hero
    {
        get;
        set
        {
            // Some are tougher than others. A damaged ship stays equally damaged.
            var share = Health / MaxHealth;
            field = value;
            Health = share * MaxHealth;
        }
    }

    /// <summary>Whether it is within reach of the gun of its own base, where a defender is at its best.</summary>
    public bool NearHome { get; set; }

    /// <summary>What a shot or beam does to a target, depending on the level and role of the hero.</summary>
    public double PowerAgainst(ITarget target)
    {
        var hero = HeroClass.Of(Hero);
        return Power * target switch
        {
            Rock => hero.Rocks * (NearHome ? hero.HomeRocks : 1),
            MonsterPart => hero.Monsters,
            Ship or HomeBase or Drone => hero.Opponents * (NearHome ? hero.HomeOpponents : 1),
            _ => 1,
        };
    }
    /// <summary>Seconds until the skill can be used again.</summary>
    public double SkillReadyIn { get; private set; }
    /// <summary>Seconds left of a dash.</summary>
    public double DashFor { get; private set; }
    private double _topSpeed = MaxSpeed;
    /// <summary>What it can fly now. Goes down slowly after a dash.</summary>
    public double TopSpeed => _topSpeed;

    /// <summary>The same for the big skill.</summary>
    public double BigReadyIn { get; private set; }
    /// <summary>Seconds left of a ghost lap, and of an umbrella.</summary>
    public double GhostFor { get; set; }
    public double UmbrellaFor { get; set; }
    /// <summary>Seconds left of flying at half speed, after a whistle.</summary>
    public double SlowFor { get; set; }

    /// <summary>Earned in this match, and separate from the score.</summary>
    public int Experience { get; private set; }
    public int HeroLevel => HeroLevels.Of(Experience);

    /// <summary>A new level can mean more health. A damaged ship stays equally damaged.</summary>
    public void Learn(int experience)
    {
        var share = Health / MaxHealth;
        Experience += experience;
        Health = share * MaxHealth;
    }

    /// <summary>Starts the wait for the next time.</summary>
    public void SkillUsed(bool big = false)
    {
        var pause = HeroLevel >= HeroLevels.Quick ? HeroLevels.QuickPause : 1;
        if (big) BigReadyIn = HeroClass.Of(Hero).BigPause * pause;
        else SkillReadyIn = HeroClass.Of(Hero).SkillPause * pause;
    }

    /// <summary>Makes the wait for the skill at most this long, to try it many times.</summary>
    public void HurrySkill(double seconds) => SkillReadyIn = Math.Min(SkillReadyIn, seconds);

    /// <summary>Time passes for the skills.</summary>
    public void Rest(double seconds)
    {
        SkillReadyIn = Math.Max(0, SkillReadyIn - seconds);
        BigReadyIn = Math.Max(0, BigReadyIn - seconds);
        GhostFor = Math.Max(0, GhostFor - seconds);
        UmbrellaFor = Math.Max(0, UmbrellaFor - seconds);
        SlowFor = Math.Max(0, SlowFor - seconds);
    }

    public void Dash()
    {
        DashFor = HeroClass.DashSeconds;
        (VelocityX, VelocityY) = (Math.Cos(Angle) * HeroClass.DashSpeed, Math.Sin(Angle) * HeroClass.DashSpeed);
    }

    public int Level { get; private set; }
    public ShipClass Class => ShipClass.Levels[Level];
    public double MaxHealth => Math.Round(Class.Health * HeroClass.Of(Hero).Health * (1 + HeroLevels.Boost * (HeroLevel / 2)), 1);
    /// <summary>What its shots and beams do, compared to a ship at level 1.</summary>
    public double Power => 1 + HeroLevels.Boost * (HeroLevel / 2);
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

    public double Health { get; private set; } = ShipClass.Levels[0].Health * HeroClass.Of(default).Health;

    /// <summary>Takes damage before the ship does. Comes from power-ups.</summary>
    public double Shield { get; set; }

    /// <summary>Chosen by the player, so that people who play differently well can play together. World.HelpFor has what the difficulty allows of it.</summary>
    public HelpLevel Help { get; set; }

    /// <summary>Only goes up, and decides who did best. Coins are for spending.</summary>
    public int Score { get; set; }
    public int Coins { get; set; }

    /// <summary>To ships of the other team and their base, in this match.</summary>
    public double DamageDone { get; set; }
    public int Kills { get; private set; }
    /// <summary>How often it was destroyed in this match, by ships, rocks or guns.</summary>
    public int Deaths { get; private set; }

    /// <summary>The part of DamageDone that was to the base.</summary>
    public double BaseDamage { get; set; }
    public int RocksBroken { get; set; }
    public int MonstersBeaten { get; set; }
    /// <summary>What the coins that it picked up were worth.</summary>
    public int CoinsFound { get; set; }
    /// <summary>Seconds in this match, for whoever flies it now.</summary>
    public double Flown { get; set; }
    /// <summary>A computer goes on with what a player reached in this match, so the numbers belong to neither of them.</summary>
    public bool TakenOver { get; set; }

    private void ForgetNumbers()
    {
        (Score, DamageDone, BaseDamage, Kills, Deaths) = (0, 0, 0, 0, 0);
        (RocksBroken, MonstersBeaten, CoinsFound, Flown, TakenOver) = (0, 0, 0, 0, false);
    }

    /// <summary>Whether the small starter items are for sale: from the start until the ship leaves its base.</summary>
    public bool CanBuyStarters { get; set; }

    /// <summary>Until the ship leaves its base for the first time in a match, or after another player took it over.</summary>
    public bool CanPickHero { get; set; }

    /// <summary>A new player gets everything the ship has, except for what others have achieved with it.</summary>
    public void HandOver()
    {
        ForgetNumbers();
        (Ready, CanPickHero) = (false, true);
        (Input, _wantsToFire) = (default, false);
    }

    /// <summary>Whether its player wants to skip the rest of the results.</summary>
    public bool Ready { get; set; }

    /// <summary>Everything starts over with a new match, except for the player's color and team.</summary>
    public void Reset(int coins)
    {
        Array.Clear(_ammunition);
        LoseSaved();
        Repairing = Upgrading = ShieldComing = 0;
        Experience = 0;
        SetLevel(0);
        (Weapon, Input, _wantsToFire, _reload) = (Weapon.Basic, default, false, 0);
        (Health, Shield, RespawnIn, ProtectedFor, JustDestroyed) = (MaxHealth, 0, 0, 0, false);
        (SkillReadyIn, BigReadyIn, DashFor, GhostFor, UmbrellaFor, SlowFor) = (0, 0, 0, 0, 0, 0);
        ForgetNumbers();
        (Coins, Ready, CanBuyStarters, CanPickHero) = (coins, false, true, true);
    }

    public Weapon Weapon { get; private set; }

    /// <summary>What is left for each weapon. The basic gun, the first one, never runs out.</summary>
    public IReadOnlyList<int> Ammunition => _ammunition;
    private readonly int[] _ammunition = new int[WeaponClass.Count];

    /// <summary>Switches weapon, unless that one is empty.</summary>
    public void SelectWeapon(Weapon weapon)
    {
        if (weapon == Weapon.Basic || (Enum.IsDefined(weapon) && _ammunition[(int)weapon] > 0)) Weapon = weapon;
    }

    public void AddAmmunition(Weapon weapon) => AddAmmunition(weapon, WeaponClass.Of(weapon).Ammunition);
    public void AddAmmunition(Weapon weapon, int count) => _ammunition[(int)weapon] += Math.Min(count, RoomFor(weapon));
    public int RoomFor(Weapon weapon) => WeaponClass.Of(weapon).Most - _ammunition[(int)weapon];
    public void AddShield(double amount) => Shield = Math.Min(MaxShield, Shield + amount);
    /// <summary>Leaves this share of full health, for a lesson about repairs.</summary>
    public void Wear(double share) => Health = Math.Min(Health, MaxHealth * share);
    public void Heal(double amount) => Health = Math.Min(MaxHealth, Health + amount);

    /// <summary>Health per second that comes back by itself, everywhere and for free, for a player with help.</summary>
    private static readonly double[] HelpHealing = [0, 1.0 / 5, 1.0 / 2];
    public void HealWithHelp(HelpLevel help, double seconds) => Heal(HelpHealing[(int)help] * seconds);

    public const double RepairPerSecond = 10;

    /// <summary>Health that is paid for and still to come, as long as it stays in the base.</summary>
    public double Repairing { get; private set; }
    private double _repaired;
    private int _repairPrice;

    /// <summary>Starts a repair that has just been paid.</summary>
    public void StartRepair(int price) =>
        (Repairing, _repaired, _repairPrice) = (Math.Min(MissingHealth, price * Shop.HealthPerCoin), 0, price);

    /// <summary>Goes on with the repair. It ends when the ship leaves the base.</summary>
    public void StepRepair(double seconds)
    {
        if (Repairing <= 0) return;
        if (!Alive || !InBase)
        {
            StopRepair();
            return;
        }
        var step = Math.Min(Math.Min(Repairing, MissingHealth), RepairPerSecond * seconds);
        Health += step;
        _repaired += step;
        Repairing -= step;
        if (MissingHealth < 1e-9) Health = MaxHealth;
        if (Repairing < 1e-9 || Health >= MaxHealth) StopRepair();
    }

    /// <summary>Gives back the coins for what wasn't repaired.</summary>
    public void StopRepair()
    {
        if (Repairing > 1e-9) Coins += _repairPrice - (int)Math.Ceiling(_repaired / Shop.HealthPerCoin - 1e-9);
        Repairing = 0;
    }

    public const double ShieldPerSecond = 10;

    /// <summary>Shield that is paid for and still to come, as long as it stays in the base. More can be bought meanwhile.</summary>
    public double ShieldComing { get; private set; }
    private double _shieldOrdered;
    private int _shieldPaid;

    /// <summary>Starts to load shield that has just been paid, or adds it to what is loading.</summary>
    public void LoadShield(double amount, int price)
    {
        if (ShieldComing <= 0) (_shieldOrdered, _shieldPaid) = (0, 0);
        amount = Math.Min(amount, MissingShield - ShieldComing);
        ShieldComing += amount;
        _shieldOrdered += amount;
        _shieldPaid += price;
    }

    /// <summary>Goes on with the loading. What doesn't come, because the ship leaves or its shield got full in another way, is paid back.</summary>
    public void StepShield(double seconds)
    {
        if (ShieldComing <= 0) return;
        var stays = Alive && InBase;
        if (stays)
        {
            var step = Math.Min(Math.Min(ShieldComing, MissingShield), ShieldPerSecond * seconds);
            Shield += step;
            ShieldComing -= step;
            if (MissingShield < 1e-9) Shield = MaxShield;
            if (ShieldComing < 1e-9) ShieldComing = 0;
        }
        if (stays && Shield < MaxShield) return;
        Coins += (int)Math.Floor(_shieldPaid * ShieldComing / _shieldOrdered + 1e-9);
        ShieldComing = 0;
    }

    public const double UpgradeSeconds = 5;

    /// <summary>Seconds until the ship is one level higher, as long as it stays in the base. A repair can go on at the same time.</summary>
    public double Upgrading { get; private set; }

    /// <summary>What the next level costs, or null when this is the best ship.</summary>
    public int? UpgradePrice => Level + 1 < ShipClass.Levels.Length ? ShipClass.Levels[Level + 1].Price : null;
    private int _upgradePaid;

    /// <summary>Starts an upgrade that has just been paid.</summary>
    public void StartUpgrade(int price) => (Upgrading, _upgradePaid) = (UpgradeSeconds, price);

    /// <summary>Goes on with the upgrade. A ship that leaves the base too early gets all the coins back.</summary>
    public void StepUpgrade(double seconds)
    {
        if (Upgrading <= 0) return;
        if (!Alive || !InBase)
        {
            Coins += _upgradePaid;
            Upgrading = 0;
            return;
        }
        Upgrading -= seconds;
        if (Upgrading > 1e-9) return;
        Upgrading = 0;
        // The new parts are whole and the old damage stays, so that a repair just goes on.
        var before = MaxHealth;
        Level++;
        Health += MaxHealth - before;
    }

    public const int MaxSaved = 3; // of each kind

    /// <summary>Health and shield pickups kept for later, from small to large.</summary>
    public IReadOnlyList<int> SavedHealth => _savedHealth;
    public IReadOnlyList<int> SavedShield => _savedShield;
    private readonly List<int> _savedHealth = [];
    private readonly List<int> _savedShield = [];

    private double MissingHealth => MaxHealth - Health;
    private double MissingShield => MaxShield - Shield;

    /// <summary>
    /// Uses a health or shield pickup at once if all of it fits, and otherwise saves it.
    /// With no room left to save it, it is used for whatever it gives. Returns false when it gives nothing.
    /// </summary>
    public bool TakeOrSave(PickupKind kind, int amount)
    {
        var (missing, saved) = kind == PickupKind.Shield ? (MissingShield, _savedShield) : (MissingHealth, _savedHealth);
        if (amount > missing && saved.Count < MaxSaved)
        {
            saved.Add(amount);
            saved.Sort();
            return true;
        }
        if (missing <= 0) return false;
        Give(kind, amount);
        return true;
    }

    /// <summary>Uses the largest saved one that fits, or else the smallest, so that as little as possible is wasted.</summary>
    public bool UseSaved(PickupKind kind)
    {
        if (kind is not (PickupKind.Shield or PickupKind.Repair) || !Alive) return false;
        var (missing, saved) = kind == PickupKind.Shield ? (MissingShield, _savedShield) : (MissingHealth, _savedHealth);
        if (saved.Count == 0 || missing <= 0) return false;
        var index = Math.Max(0, saved.FindLastIndex(amount => amount <= missing));
        var chosen = saved[index];
        saved.RemoveAt(index);
        Give(kind, chosen);
        return true;
    }

    private void Give(PickupKind kind, int amount)
    {
        if (kind == PickupKind.Shield) AddShield(amount);
        else Heal(amount);
    }

    private void LoseSaved()
    {
        _savedHealth.Clear();
        _savedShield.Clear();
    }

    public bool Alive => Health > 0;

    /// <summary>Seconds until a destroyed ship comes back.</summary>
    public double RespawnIn { get; private set; }

    /// <summary>Seconds left during which a ship that came back can't be hurt. They only count outside the base.</summary>
    public double ProtectedFor { get; private set; }

    /// <summary>Changes the kind of ship at once. A damaged ship stays equally damaged.</summary>
    public void SetLevel(int level)
    {
        if (level < 0 || level >= ShipClass.Levels.Length) return;
        StopRepair();
        var share = Health / MaxHealth;
        Level = level;
        Health = share * MaxHealth;
    }

    public void TakeDamage(double amount, Ship? by = null)
    {
        if (!Alive || ProtectedFor > 0 || GhostFor > 0) return;

        if (by is not null && by.Side != Side) by.DamageDone += Math.Min(amount, Shield + Health);
        var absorbed = Math.Min(Shield, amount);
        Shield -= absorbed;
        Health = Math.Max(0, Health - (amount - absorbed));
        if (Alive) return;

        RespawnIn = RespawnSeconds;
        Shield = 0;
        DashFor = UmbrellaFor = SlowFor = 0;
        VelocityX = VelocityY = 0;
        JustDestroyed = true;
        Deaths++;
        // The extra weapons and what was saved are lost with the ship.
        Array.Clear(_ammunition);
        LoseSaved();
        Weapon = Weapon.Basic;
        if (by is null || by == this) return;
        by.Score += Points;
        by.Kills++;
        KilledBy = by;
    }

    /// <summary>Who destroyed it the last time, if it was a ship.</summary>
    public Ship? KilledBy { get; set; }

    /// <summary>Set until the world has dealt with it.</summary>
    public bool JustDestroyed { get; set; }

    public bool Solid => Alive && ProtectedFor <= 0 && GhostFor <= 0 && !InBase;

    /// <summary>Safe inside the home base of its own side.</summary>
    public bool InBase { get; set; }

    public bool CanShop => Alive && InBase && VelocityX * VelocityX + VelocityY * VelocityY <= Shop.MaxSpeed * Shop.MaxSpeed;

    /// <summary>Counts down while the ship is destroyed. Returns true when it is time to come back.</summary>
    public bool WaitForRespawn(double seconds)
    {
        RespawnIn = Math.Max(0, RespawnIn - seconds);
        if (RespawnIn > 0) return false;
        Health = MaxHealth;
        ProtectedFor = ProtectedSeconds;
        return true;
    }

    /// <summary>Puts the ship in its base, standing still.</summary>
    public void PlaceInBase(double x, double y, double angle)
    {
        (X, Y, Angle, VelocityX, VelocityY) = (x, y, angle, 0, 0);
        InBase = true;
    }

    /// <summary>Keeps a ship protected a little longer, so that it never turns solid inside something.</summary>
    public void ExtendProtection(double seconds) => ProtectedFor = Math.Max(ProtectedFor, seconds);

    /// <summary>Returns the weapon that goes off now, or null if the ship isn't firing, hasn't reloaded or is in its base.</summary>
    public Weapon? TryFire(double seconds)
    {
        _reload = Math.Max(0, _reload - seconds);
        var fires = Alive && !InBase && GhostFor <= 0 && _reload < 1e-9 && (_wantsToFire || Input.Fire);
        if (fires || !Alive || InBase) _wantsToFire = false;
        if (!fires) return null;

        var fired = Weapon;
        _reload = WeaponClass.Of(fired).ReloadSeconds;
        if (fired != Weapon.Basic && --_ammunition[(int)fired] == 0) Weapon = Weapon.Basic;
        return fired;
    }

    public void Step(double seconds, double worldWidth, double worldHeight)
    {
        if (!InBase) ProtectedFor = Math.Max(0, ProtectedFor - seconds);

        var thrusts = Input.Thrust;
        if (Input.Aim is { } aim)
        {
            var off = Math.IEEERemainder(aim - Angle, 2 * Math.PI);
            Angle += Math.Clamp(off, -TurnSpeed * seconds, TurnSpeed * seconds);
            thrusts &= Math.Abs(off) < ShipInput.Facing;
        }
        else
        {
            if (Input.Left) Angle -= TurnSpeed * seconds;
            if (Input.Right) Angle += TurnSpeed * seconds;
        }
        Angle = Math.IEEERemainder(Angle, 2 * Math.PI);

        // The speed that a joystick asks for. Keys, and a joystick all the way out, always ask for more.
        var wanted = Input.Aim is not null && Input.Push < 1 ? Input.Push * MaxSpeed * HeroClass.Of(Hero).TopSpeed : double.PositiveInfinity;
        if (thrusts)
        {
            var acceleration = Class.Acceleration * HeroClass.Of(Hero).Acceleration;
            var forward = VelocityX * Math.Cos(Angle) + VelocityY * Math.Sin(Angle);
            acceleration = Math.Clamp((wanted - forward) / seconds, 0, acceleration);
            VelocityX += Math.Cos(Angle) * acceleration * seconds;
            VelocityY += Math.Sin(Angle) * acceleration * seconds;
        }

        // A dash can be steered. After it, the ship comes down to its ordinary top speed within half a second.
        DashFor = InBase ? 0 : Math.Max(0, DashFor - seconds);
        if (DashFor > 0)
        {
            const double push = 2200;
            VelocityX += Math.Cos(Angle) * push * seconds;
            VelocityY += Math.Sin(Angle) * push * seconds;
        }
        _topSpeed = DashFor > 0 ? HeroClass.DashSpeed : Math.Max(MaxSpeed * HeroClass.Of(Hero).TopSpeed * (SlowFor > 0 ? HeroClass.WhistleSpeed : 1), _topSpeed - 900 * seconds);

        var scale = Math.Exp(-Drag * seconds);
        var speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY) * scale;
        if (speed > _topSpeed) scale *= _topSpeed / speed;

        // The brakes work against the direction of travel, whichever way the ship points, and stop at standstill.
        if (Input.Brake && speed > 0) scale *= Math.Max(0, 1 - Class.Braking * seconds / Math.Min(speed, _topSpeed));
        // Pulling a joystick back slows the ship down to the speed that it asks for.
        else if (thrusts && DashFor <= 0 && speed > wanted) scale *= 1 - Math.Min(Class.Braking * seconds, speed - wanted) / speed;

        // A ship's own base slows it down softly, so that it comes to rest inside. Thrusting overrides that.
        if (InBase && !Input.Thrust && speed > 0)
            scale *= Math.Max(0, Math.Exp(-BaseDrag * seconds) - BaseBraking * seconds / Math.Min(speed, _topSpeed));
        VelocityX *= scale;
        VelocityY *= scale;

        X = WrapMath.Wrap(X + VelocityX * seconds, worldWidth);
        Y = WrapMath.Wrap(Y + VelocityY * seconds, worldHeight);
    }
}
