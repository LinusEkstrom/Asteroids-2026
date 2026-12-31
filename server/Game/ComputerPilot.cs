namespace Asteroids.Server.Game;

/// <summary>What sets the difficulties apart. The ships themselves are the same as everyone else's.</summary>
/// <param name="Reaction">Seconds between decisions.</param>
/// <param name="AimError">How far off it may aim, in radians.</param>
/// <param name="Trigger">How often it fires when it could, from 0 to 1.</param>
/// <param name="Aggression">How often it goes for a ship rather than a rock when both are near.</param>
/// <param name="Sight">How far away it notices opponents.</param>
/// <param name="Speed">How fast it likes to fly.</param>
/// <param name="Raids">How often it sets out to attack the other base.</param>
/// <param name="Hero">How often it uses the skill of its hero when that would help, for each decision.</param>
/// <param name="Weapons">Whether it uses more than the basic gun, and buys more than repairs.</param>
public sealed record PilotSkill(double Reaction, double AimError, double Trigger, double Aggression, double Sight, double Speed, double Raids, double Hero, bool Weapons)
{
    private static readonly PilotSkill[] All =
    [
        new(Reaction: 0.5, AimError: 0.22, Trigger: 0.35, Aggression: 0.35, Sight: 600, Speed: 170, Raids: 0.4, Hero: 0.04, Weapons: false),
        new(Reaction: 0.38, AimError: 0.17, Trigger: 0.43, Aggression: 0.48, Sight: 700, Speed: 205, Raids: 0.45, Hero: 0.12, Weapons: true),
        new(Reaction: 0.28, AimError: 0.12, Trigger: 0.52, Aggression: 0.6, Sight: 800, Speed: 240, Raids: 0.5, Hero: 0.25, Weapons: true),
        new(Reaction: 0.2, AimError: 0.08, Trigger: 0.7, Aggression: 0.75, Sight: 1000, Speed: 280, Raids: 0.57, Hero: 0.5, Weapons: true),
        new(Reaction: 0.1, AimError: 0.03, Trigger: 1.0, Aggression: 0.9, Sight: 1200, Speed: 320, Raids: 0.65, Hero: 0.8, Weapons: true),
    ];

    public static PilotSkill Of(Difficulty difficulty) => All[(int)difficulty];
}

/// <summary>Flies a ship with the same controls as a player. It knows nothing that a player couldn't see.</summary>
public sealed class ComputerPilot(Ship ship, Random random)
{
    private const double KeepDistance = 260;
    private const double Threat = 380;           // An opponent this near is always the target.
    private const double TooClose = 120;
    private const double RoomToTurn = 240;
    private const double DodgeAhead = 0.9;       // seconds
    private const double ShoppingPause = 20;     // seconds

    public Ship Ship { get; } = ship;

    private double _untilDecision;
    private double _untilNewTarget;
    private double _untilShopping;
    private double _aimError;
    private bool _mayFire;
    private bool _wantsShip;
    private double _untilNewPlan;
    private bool _raids;
    private bool _makingRoom;

    public void Steer(World world, double seconds)
    {
        _untilDecision -= seconds;
        _untilNewTarget -= seconds;
        _untilShopping -= seconds;
        _untilNewPlan -= seconds;
        if (!Ship.Alive)
        {
            Ship.Input = default;
            return;
        }

        var skill = PilotSkill.Of(world.Difficulty);
        if (_untilDecision <= 0)
        {
            _untilDecision = skill.Reaction * (0.7 + random.NextDouble() * 0.6);
            _aimError = (random.NextDouble() * 2 - 1) * skill.AimError;
            _mayFire = random.NextDouble() < skill.Trigger;
            UseSaved();
            if (Ship.SkillReadyIn <= 0 && !Ship.InBase && random.NextDouble() < skill.Hero && SkillHelps(world)) world.UseSkill(Ship);
            if (skill.Weapons && Ship.BigReadyIn <= 0 && Ship.HeroLevel >= HeroLevels.BigSkill && !Ship.InBase && random.NextDouble() < skill.Hero && BigSkillHelps(world)) world.UseBigSkill(Ship);
        }
        if (_untilNewTarget <= 0)
        {
            _untilNewTarget = 3;
            _wantsShip = random.NextDouble() < skill.Aggression;
        }
        if (_untilNewPlan <= 0)
        {
            _untilNewPlan = 25;
            _raids = random.NextDouble() < skill.Raids * (Ship.Hero == Hero.Bulk ? 0.8 : 1); // The defender stays home more.
        }
        Ship.Input = Decide(world, skill);
    }

    /// <summary>Uses what it has saved as soon as nothing is wasted, or when it is in danger.</summary>
    private void UseSaved()
    {
        var hurt = Ship.MaxHealth - Ship.Health;
        if (Ship.SavedHealth.Count > 0 && (hurt >= Ship.SavedHealth[0] || Ship.Health < Ship.MaxHealth * 0.4)) Ship.UseSaved(PickupKind.Repair);
        if (Ship.SavedShield.Count > 0 && Game.Ship.MaxShield - Ship.Shield >= Ship.SavedShield[0]) Ship.UseSaved(PickupKind.Shield);
    }

    /// <summary>The same for the big skill. Easy ones don't use it.</summary>
    private bool BigSkillHelps(World world)
    {
        var opponent = world.Ships.Where(s => s.Side != Ship.Side && s.Solid).MinBy(s => Distance(world, s.X, s.Y));
        var away = opponent is null ? double.MaxValue : Distance(world, opponent.X, opponent.Y);
        var home = world.Bases[1 - Ship.Side];
        var raids = home.Vulnerable && Distance(world, home.X, home.Y) < 620;
        return Ship.Hero switch
        {
            Hero.Vega => Ship.Health < Ship.MaxHealth * 0.35 && (away < 500 || raids),
            Hero.Bulk => raids || away < 450 && Ship.Health < Ship.MaxHealth * 0.7,
            Hero.Magda => away is > 200 and < 600 && Hits(world, opponent!),
            Hero.Wilma => away < 550 || WildNear(world, HeroClass.CharmRange - 50, Taming.CharmSeconds),
            _ => away < 500 && Hits(world, opponent!) || raids && Hits(world, home),
        };
    }

    /// <summary>Whether this is a good moment for the skill of its hero.</summary>
    private bool SkillHelps(World world)
    {
        var opponent = world.Ships.Where(s => s.Side != Ship.Side && s.Solid).MinBy(s => Distance(world, s.X, s.Y));
        var away = opponent is null ? double.MaxValue : Distance(world, opponent.X, opponent.Y);
        switch (Ship.Hero)
        {
            case Hero.Vega:
                // To get away when it is hurt, as long as nothing is in front of it.
                return away < Threat && Ship.Health < Ship.MaxHealth * 0.4 && !Hits(world, opponent!)
                    && !world.Rocks.Any(r => Distance(world, r.X, r.Y) < 700 && Hits(world, r));
            case Hero.Bulk:
                return away < 700 && Ship.Shield <= Game.Ship.MaxShield - HeroClass.PackShield;
            case Hero.Magda:
                return world.Pickups.Count(p => world.CanPull(Ship, p) && Distance(world, p.X, p.Y) > 80) >= 2;
            case Hero.Wilma:
                // When it stops something that is about to hurt, or an opponent from getting away.
                return away < HeroClass.WhistleRange - 50 || WildNear(world, HeroClass.WhistleRange - 80, Taming.FreezeSeconds);
            default:
                var home = world.Bases[1 - Ship.Side];
                return away < 700 && Hits(world, opponent!) || home.Vulnerable && Distance(world, home.X, home.Y) < 700 && Hits(world, home);
        }
    }

    /// <summary>Whether a wild monster is near that a skill works on for a second or more.</summary>
    private bool WildNear(World world, double range, Func<int, int, double> seconds) => world.Monsters.Any(m => m is { Alive: true, WakesIn: <= 0, Friend: null }
        && seconds(Ship.HeroLevel, m.Level) >= 1 && Distance(world, m.X, m.Y) < range);

    private ShipInput Decide(World world, PilotSkill skill)
    {
        if (!Ship.InBase && FleePull(world) is { } flee) return flee;
        if ((Ship.Upgrading > 0 || Ship.ShieldComing > 0) && Ship.InBase) return new ShipInput(false, false, false, Brake: true);
        // Waits until it is in good shape, but not for the last bit. Leaving gives back the rest of the coins.
        if (Ship.Repairing > 0 && Ship.InBase && Ship.Health < Ship.MaxHealth * GoodShape) return new ShipInput(false, false, false, Brake: true);
        if (WantsToShop(world, skill))
        {
            if (Ship.CanShop) GoShopping(world, skill);
            else if (Dodge(world, null) is { } dodgeOnTheWay && !Ship.InBase) return dodgeOnTheWay;
            else return FlyHome(world, skill);
        }

        var opponent = world.Ships.Where(s => s.Side != Ship.Side && s.Alive && !s.InBase).MinBy(s => Distance(world, s.X, s.Y));
        // A defender looks for rocks near its own base, where it is good at them.
        var guards = Ship.Hero == Hero.Bulk ? world.Bases[Ship.Side] : null;
        var rock = world.Rocks.Where(r => r.Alive && !IsPulled(world, r.X, r.Y)).MinBy(r => Distance(world, r.X, r.Y) + (guards is null ? 0 : world.Room(r, guards.X, guards.Y)));
        var opponentAway = opponent is null ? double.MaxValue : Distance(world, opponent.X, opponent.Y);
        var threatened = opponentAway < Threat;
        ITarget? target = threatened || opponentAway < skill.Sight && _wantsShip || rock is null ? opponent : rock;

        // A monster this close can't be ignored, and is worth hunting.
        // Easy ones are no match for the Star Kraken or the Gravity Gulper alone, so they only help when somebody has hurt it badly.
        var monster = world.Monsters.Where(m => m is { Alive: true, WakesIn: <= 0 } && m.Friend?.Side != Ship.Side && (m is not (StarKraken or GravityGulper) || skill.Weapons || m.Health < m.MaxHealth * 0.7)).MinBy(m => Distance(world, m.X, m.Y));
        if (!threatened && monster is not null && Distance(world, monster.X, monster.Y) < (monster is StarKraken ? KrakenSight : monster is GravityGulper ? GulperSight : Ship.Hero == Hero.Wilma ? HunterSight : Threat))
            target = monster.Parts.MinBy(p => Distance(world, p.X, p.Y));

        if (!threatened && target is not MonsterPart && StationTarget(world, skill) is { } hostile) target = hostile;

        var enemyBase = world.Bases[1 - Ship.Side];
        // Drones that are this close would only follow it around.
        if (!threatened && target is not (MonsterPart or Station or Stinger)
            && enemyBase.Drones.Flying.Where(d => d.Alive && Distance(world, d.X, d.Y) < DroneSight).MinBy(d => Distance(world, d.X, d.Y)) is { } drone) target = drone;
        if (target is not (MonsterPart or Station or Fighter) && Raids(world) && !threatened) target = enemyBase;

        if (Dodge(world, target) is { } dodge) return dodge;
        if (!Ship.InBase && DodgeStrike(world, skill) is { } aside) return aside;

        // The better it is, the longer the way that is worth it.
        double Sight(Pickup p) => threatened ? 150 : 420 + 200 * (int)p.Level;
        var pickup = world.Pickups.Where(p => p.Age < Pickup.Lifetime - 3 && p.IsUsefulTo(Ship) && Distance(world, p.X, p.Y) < Sight(p) && !IsPulled(world, p.X, p.Y)).MinBy(p => Distance(world, p.X, p.Y) / Sight(p));
        if (pickup is not null)
            return FlyTowards(world, pickup.X, pickup.Y, Math.Min(skill.Speed, 60 + Distance(world, pickup.X, pickup.Y)));

        // Two ships that end up side by side would only turn around each other, so fly off a bit and come back shooting.
        _makingRoom = opponentAway < (_makingRoom ? RoomToTurn : TooClose);
        if (_makingRoom)
        {
            var (dx, dy) = Towards(world, opponent!.X, opponent.Y);
            var sideways = Math.Atan2(-dy, -dx) + 0.6;
            return FlyTowards(world, Ship.X + Math.Cos(sideways) * 200, Ship.Y + Math.Sin(sideways) * 200, skill.Speed) with { Fire = _mayFire && Hits(world, opponent) };
        }

        return target is null ? new ShipInput(false, false, false, Brake: true) : Attack(world, skill, target);
    }

    /// <summary>A Stinger that is after it, or the station itself when it is near and the ship is in good shape. Easy ones, and those on their way to the other base, leave the station alone.</summary>
    private ITarget? StationTarget(World world, PilotSkill skill)
    {
        if (world.Station is not { Solid: true } station) return null;
        if (station.IsAngryAt(Ship) && station.Stingers.Where(s => Distance(world, s.X, s.Y) < StingerSight).MinBy(s => Distance(world, s.X, s.Y)) is { } stinger) return stinger;
        if (!skill.Weapons || Raids(world) || Ship.Health < Ship.MaxHealth * GoodShape || Distance(world, station.X, station.Y) > StationSight) return null;
        // It is too strong for one alone, until its shield is gone.
        return station.Shield <= 0 || world.Ships.Any(s => s != Ship && s.Side == Ship.Side && s.Solid && world.Room(s, station.X, station.Y) < StationSight) ? station : null;
    }

    private bool Raids(World world) => _raids && world.Bases[1 - Ship.Side].Vulnerable;

    private const double StingerSight = 300;
    private const double DroneSight = 300;
    private const double StationSight = 700;
    private const double KrakenSight = 800;
    private const double GulperSight = 1000;
    private const double OutsidePull = 110;       // Room to stop in, when it hunts the Gravity Gulper.
    private const double GoodShape = 0.75;
    private const double HunterSight = 900;

    private static IEnumerable<Monster> Pulling(World world) => world.Monsters.Where(m => m is { Alive: true, WakesIn: <= 0, PullReach: > 0 });

    private static bool IsPulled(World world, double x, double y) => Pulling(world).Any(m => world.Room(m.Parts[0], x, y) + m.Parts[0].Radius < m.PullReach);

    /// <summary>Straight away from the Gravity Gulper with full thrust, when it pulls.</summary>
    private ShipInput? FleePull(World world)
    {
        if (Pulling(world).FirstOrDefault(m => Distance(world, m.X, m.Y) < m.PullReach + 20) is not { } monster) return null;
        var (dx, dy) = Towards(world, monster.X, monster.Y);
        var off = TurnTo(Math.Atan2(-dy, -dx));
        return new ShipInput(off < -0.04, off > 0.04, Thrust: Math.Abs(off) < 1.0, Brake: Math.Abs(off) >= 1.0);
    }

    /// <summary>Moves aside when an arm of the Star Kraken is about to strike. Easy ones notice late.</summary>
    private ShipInput? DodgeStrike(World world, PilotSkill skill)
    {
        foreach (var monster in world.Monsters)
            foreach (var strike in monster.Strikes)
            {
                if (strike.HasHit || strike.Age < skill.Reaction) continue;
                var (dx, dy) = Towards(world, monster.X, monster.Y);
                var (alongX, alongY) = (Math.Cos(strike.Angle), Math.Sin(strike.Angle));
                if (-(dx * alongX + dy * alongY) is var along && (along < 0 || along > strike.Length + 30)) continue;
                var beside = dx * alongY - dy * alongX;
                if (Math.Abs(beside) > Strike.HalfWidth + Ship.Radius + 15) continue;
                var side = beside >= 0 ? -1 : 1;
                var off = TurnTo(Math.Atan2(alongX * -side, alongY * side));
                return new ShipInput(off < -0.04, off > 0.04, Thrust: Math.Abs(off) < 1.0);
            }
        return null;
    }

    private ShipInput Attack(World world, PilotSkill skill, ITarget target)
    {
        var (dx, dy) = Towards(world, target.X, target.Y);
        var distance = Math.Sqrt(dx * dx + dy * dy);
        ChooseWeapon(skill, distance);

        // Aim where the target will be. Shots keep the speed of the ship that fires them, so only the difference counts.
        var weapon = WeaponClass.Of(Ship.Weapon);
        var flight = weapon.Shot is { } shot ? distance / ShotClass.Of(shot).Speed : 0;
        var (velocityX, velocityY) = World.VelocityOf(target);
        var relativeX = velocityX - Ship.VelocityX;
        var relativeY = velocityY - Ship.VelocityY;
        var off = TurnTo(Math.Atan2(dy + relativeY * flight, dx + relativeX * flight) + _aimError);

        // Its size counts too, because everyone shoots at it from as far away as possible.
        var gulper = (target as MonsterPart)?.Monster as GravityGulper;
        var reach = (weapon.Shot is null ? weapon.BeamLength : gulper is null ? 620 : 700) + (gulper is null ? 0 : target.Radius);
        var closing = distance > 0 ? -(relativeX * dx + relativeY * dy) / distance : 0;
        var close = distance < (gulper is not null ? gulper.PullReach + OutsidePull - target.Radius : target is MonsterPart { Monster: StarKraken } ? StarKraken.Reach : KeepDistance) + (target is HomeBase ? HomeBase.Size : target.Radius);
        return new ShipInput(off < -0.04, off > 0.04,
            Thrust: Math.Abs(off) < 0.4 && (Ship.InBase || !close && closing < skill.Speed),
            Brake: !Ship.InBase && close && closing > 20,
            Fire: _mayFire && target.Solid && distance < reach && Math.Abs(off) < 0.12 + target.Radius / Math.Max(distance, 1));
    }

    /// <summary>Whether the ship points at the target right now.</summary>
    private bool Hits(World world, ITarget target)
    {
        var (dx, dy) = Towards(world, target.X, target.Y);
        return target.Solid && Math.Abs(TurnTo(Math.Atan2(dy, dx))) < 0.12 + target.Radius / Math.Max(Math.Sqrt(dx * dx + dy * dy), 1);
    }

    private void ChooseWeapon(PilotSkill skill, double distance)
    {
        if (!skill.Weapons) return;
        bool Has(Weapon weapon) => Ship.Ammunition[(int)weapon] > 0;
        Ship.SelectWeapon(
            Has(Weapon.Laser) && distance < 650 ? Weapon.Laser
            : Has(Weapon.ClusterBomb) && distance is > 150 and < 550 ? Weapon.ClusterBomb
            // They only turn a little, so they are for far away. Heavy shots do more up close.
            : Has(Weapon.HomingMissile) && distance > 300 ? Weapon.HomingMissile
            : Has(Weapon.Heavy) ? Weapon.Heavy : Weapon.Basic);
    }

    /// <summary>Steers sideways when something is about to hit the ship, or returns null when the way is clear.</summary>
    private ShipInput? Dodge(World world, ITarget? target)
    {
        var soonest = DodgeAhead;
        (double X, double Y)? away = null;
        void Check(double x, double y, double velocityX, double velocityY, double radius)
        {
            var (dx, dy) = Towards(world, x, y);
            var (vx, vy) = (velocityX - Ship.VelocityX, velocityY - Ship.VelocityY);
            var speed = vx * vx + vy * vy;
            if (speed < 400) return;
            var when = -(dx * vx + dy * vy) / speed;
            if (when <= 0 || when >= soonest) return;
            var (missX, missY) = (dx + vx * when, dy + vy * when);
            var miss = Math.Sqrt(missX * missX + missY * missY);
            if (miss > radius + Ship.Radius + 14) return;
            soonest = when;
            // Away from where it will pass, or sideways if it would hit in the middle.
            away = miss > 1 ? (-missX, -missY) : (-vy, vx);
        }

        foreach (var rock in world.Rocks)
        {
            // There is time to shoot a rock that is the target, unless it is really close.
            if (rock == target && Distance(world, rock.X, rock.Y) > rock.Radius + 140) continue;
            Check(rock.X, rock.Y, rock.VelocityX, rock.VelocityY, rock.Radius);
        }
        foreach (var monster in world.Monsters)
            if (monster.Friend?.Side != Ship.Side && (target is not MonsterPart || Distance(world, monster.X, monster.Y) < TooClose)) Check(monster.X, monster.Y, monster.VelocityX, monster.VelocityY, monster.Parts[0].Radius);
        foreach (var other in world.Ships)
            if (other != Ship && other.Solid && (other != target || Distance(world, other.X, other.Y) < TooClose)) Check(other.X, other.Y, other.VelocityX, other.VelocityY, other.Radius);
        foreach (var home in world.Bases)
            if (home.Side != Ship.Side && (home != target || Distance(world, home.X, home.Y) < HomeBase.Size + 100)) Check(home.X, home.Y, 0, 0, HomeBase.Size);

        if (world.Station is { Solid: true } station && (station != target || Distance(world, station.X, station.Y) < station.Radius + 100)) Check(station.X, station.Y, 0, 0, station.Radius);

        if (away is not { } direction) return null;
        var off = TurnTo(Math.Atan2(direction.Y, direction.X));
        // Thrust when it helps, and otherwise brake while turning.
        return new ShipInput(off < -0.04, off > 0.04, Thrust: Math.Abs(off) < 1.0, Brake: Math.Abs(off) >= 1.0);
    }

    /// <summary>Flies to a place at the wanted speed, correcting for the speed that it already has.</summary>
    private ShipInput FlyTowards(World world, double x, double y, double speed)
    {
        var (dx, dy) = Towards(world, x, y);
        var distance = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var (needX, needY) = (dx / distance * speed - Ship.VelocityX, dy / distance * speed - Ship.VelocityY);
        var need = Math.Sqrt(needX * needX + needY * needY);
        if (need < 25) return default;
        var off = TurnTo(Math.Atan2(needY, needX));
        var tooFast = Ship.VelocityX * dx + Ship.VelocityY * dy > distance * (speed + 40);
        return new ShipInput(off < -0.04, off > 0.04, Thrust: Math.Abs(off) < 0.35, Brake: tooFast);
    }

    private ShipInput FlyHome(World world, PilotSkill skill)
    {
        if (Ship.InBase) return new ShipInput(false, false, false, Brake: true);
        var home = world.Bases.First(b => b.Side == Ship.Side);
        return FlyTowards(world, home.X, home.Y, Math.Min(skill.Speed, 80 + Distance(world, home.X, home.Y) / 2));
    }

    /// <summary>Whether to heal the base. Easy ones don't think of that. If the others healed sooner, or bought shield too, most matches would run out of time.</summary>
    private bool WantsToHealBase(World world, PilotSkill skill) =>
        skill.Weapons && world.BaseSales && world.Bases[Ship.Side] is { Health: < HomeBase.MaxHealth * 0.4, Healing: <= 0 }
        && Ship.Coins >= Shop.Prices[(int)ShopItem.BaseHealing];

    private bool WantsToShop(World world, PilotSkill skill)
    {
        if (_untilShopping > 0) return false;
        return Ship.Health < Ship.MaxHealth * 0.4 && Ship.Coins * Shop.HealthPerCoin >= Ship.MaxHealth * 0.3
            || skill.Weapons && Ship.Coins >= 150
            || WantsToHealBase(world, skill);
    }

    private void GoShopping(World world, PilotSkill skill)
    {
        _untilShopping = ShoppingPause;
        Shop.TryBuy(Ship, ShopItem.Repair);
        if (!skill.Weapons) return;
        if (WantsToHealBase(world, skill)) world.Buy(Ship, ShopItem.BaseHealing);
        if (random.NextDouble() < 0.5) world.Buy(Ship, ShopItem.BaseGun);
        // The defender thinks more of the base.
        if (random.NextDouble() < (world.Bases[Ship.Side].Drones.Installed || Ship.Hero == Hero.Bulk ? 0.6 : 0.3)) world.Buy(Ship, ShopItem.Drones);
        foreach (var item in new[] { ShopItem.ShipUpgrade, ShopItem.Shield, ShopItem.Heavy, ShopItem.HomingMissile })
            Shop.TryBuy(Ship, item);
    }

    private double TurnTo(double angle) => WrapMath.Delta(Ship.Angle, angle, 2 * Math.PI);

    private (double X, double Y) Towards(World world, double x, double y) =>
        (WrapMath.Delta(Ship.X, x, world.Width), WrapMath.Delta(Ship.Y, y, world.Height));

    private double Distance(World world, double x, double y)
    {
        var (dx, dy) = Towards(world, x, y);
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
