namespace Asteroids.Server.Game;

/// <summary>What a new player learns, in this order. client/src/tutorial.ts has the words.</summary>
public enum TutorialStep { Gold, Stop, Shoot, Shop, Missiles, Danger, Moth, Heal, Hero, Skill, Base, Done }

/// <summary>The part of the rules that teaches one new player to play. A destroyed ship just starts again in its base, and the lesson waits for as long as it takes.</summary>
public sealed partial class World
{
    /// <summary>A little more than a screen, so that the base is never far away.</summary>
    public const double TutorialWidth = 2200, TutorialHeight = 1240;
    private const double Never = 1e9; // seconds
    /// <summary>Starts at once, and nothing comes by the clock.</summary>
    public static readonly MatchRules TutorialRules = new()
    {
        Waiting = 0, Opening = 0, StartCoins = 0, BaseSafe = 0, BaseSalesEnd = 0, Length = Never,
        Moths = Never, Ray = Never, Station = Never, StationAgain = Never, Kraken = Never, KrakenAgain = Never, Gulper = Never,
    };

    private const int GoldValue = 25; // the coins that look like gold
    private const double WeakBase = 300; // health
    private const double HelpAfter = 30; // seconds with a moth that is hard to hit

    private bool _isTutorial;
    private bool _entered;
    private double _stepTime;
    /// <summary>In this step, so that stopping means something.</summary>
    private bool _wasFast;
    private int _skillUses;
    private double _skillWait, _skillUsedAt;
    private const double SkillShows = 1.5; // seconds after the last try
    private const int SkillTries = 3;
    private const double QuickSkill = 2; // seconds until a skill is ready again
    private TutorialStep _step;

    /// <summary>What the player learns now, or null in an ordinary game.</summary>
    public TutorialStep? Tutorial => _isTutorial ? _step : null;

    /// <summary>Makes this world a tutorial. Has to come before the player.</summary>
    public void TeachPlayer() => _isTutorial = true;

    private void StartTutorial()
    {
        Phase = MatchPhase.Playing;
        GoTo(TutorialStep.Gold);
    }

    private void GoTo(TutorialStep step) => (_step, _entered, _stepTime, _wasFast) = (step, false, 0, false);

    /// <summary>Where the arrow points now, if there is anything to find.</summary>
    public (double X, double Y)? TutorialTarget
    {
        get
        {
            if (!_isTutorial || _step is TutorialStep.Stop or TutorialStep.Hero or TutorialStep.Done || _ships.Count == 0) return null;
            if (_step is TutorialStep.Shop or TutorialStep.Heal) return (AllBases[0].X, AllBases[0].Y);
            if (_step == TutorialStep.Base) return (AllBases[1].X, AllBases[1].Y);
            var ship = _ships[0];
            if (_step == TutorialStep.Skill && (ship.Hero < Hero.Magda || ship.SkillReadyIn > 0)) return null; // These skills need nothing.
            double Away(double x, double y) => Math.Pow(WrapMath.Delta(ship.X, x, Width), 2) + Math.Pow(WrapMath.Delta(ship.Y, y, Height), 2);
            var things = _monsters.Where(m => m.Alive).Select(m => (m.X, m.Y)).ToList();
            if (things.Count == 0) things = [.. _rocks.Where(r => r.Alive && r.ThrownBy is null).Select(r => (r.X, r.Y))];
            if (things.Count == 0) things = [.. _pickups.Select(p => (p.X, p.Y))];
            return things.Count == 0 ? null : things.MinBy(t => Away(t.X, t.Y));
        }
    }

    /// <summary>Goes on to the next step, unless the player is there already.</summary>
    public void SkipStep(TutorialStep from)
    {
        if (!_isTutorial || _step != from || !_entered || from == TutorialStep.Done) return;
        _rocks.Clear();
        _pickups.Clear();
        _monsters.Clear();
        if (from == TutorialStep.Shop && _ships.Count > 0) _ships[0].AddAmmunition(Weapon.HomingMissile);
        GoTo(from + 1);
    }

    private void StepTutorial(double seconds)
    {
        if (_ships.Count == 0) return;
        var ship = _ships[0];
        if (!_entered)
        {
            _entered = true;
            Enter(ship);
        }
        _stepTime += seconds;
        if (_step < TutorialStep.Danger) ship.Shield = Ship.MaxShield;

        if (_step == TutorialStep.Skill)
        {
            if (ship.SkillReadyIn > _skillWait) (_skillUses, _skillUsedAt) = (_skillUses + 1, _stepTime);
            else if (ship.SkillReadyIn <= 0 && _skillUses < SkillTries) GiveSkillSomethingToDo(ship);
        }
        ship.HurrySkill(QuickSkill);
        _skillWait = ship.SkillReadyIn;

        var allBroken = _rocks.Count == 0 && _monsters.Count == 0;
        var speed = Math.Sqrt(ship.VelocityX * ship.VelocityX + ship.VelocityY * ship.VelocityY);
        if (_step == TutorialStep.Moth && _stepTime > HelpAfter)
            foreach (var moth in _monsters.Where(m => m.FrozenFor <= 0)) moth.Freeze(5);
        _wasFast |= speed > 100;
        var done = _step switch
        {
            TutorialStep.Gold => _pickups.Count == 0,
            TutorialStep.Stop => speed < 50 && (_wasFast || _stepTime > 1.5),
            TutorialStep.Shoot => allBroken && _pickups.Count == 0,
            TutorialStep.Shop => ship.Ammunition[(int)Weapon.HomingMissile] > 0,
            TutorialStep.Danger => _monsters.Count > 0 || allBroken,
            TutorialStep.Missiles or TutorialStep.Moth => allBroken,
            TutorialStep.Heal => _stepTime > 1 && ship.Alive && ship.Health >= ship.MaxHealth,
            TutorialStep.Skill => _skillUses >= SkillTries && _stepTime - _skillUsedAt > SkillShows,
            TutorialStep.Base => AllBases[1].Health <= 0,
            _ => false,
        };
        if (!done) return;
        if (_step == TutorialStep.Skill)
        {
            _rocks.Clear();
            _monsters.Clear();
        }
        GoTo(_step + 1);
    }

    private void Enter(Ship ship)
    {
        var home = AllBases[0];
        switch (_step)
        {
            case TutorialStep.Gold:
                ship.Hero = Hero.Bulk; // Slow to start, and so easy to steer.
                ship.CanPickHero = ship.CanBuyStarters = false;
                ship.PlaceInBase(home.X + 60, home.Y, 0);
                AddGold(home.X + 330, home.Y - 60);
                AddGold(home.X + 470, home.Y + 110);
                break;
            case TutorialStep.Shoot:
                AddTutorialRock(ship, 330, 0);
                break;
            case TutorialStep.Shop:
                ship.Coins = Math.Max(ship.Coins, Shop.Prices[(int)ShopItem.HomingMissile]);
                break;
            case TutorialStep.Missiles:
                AddTutorialRock(ship, 520, 15);
                break;
            case TutorialStep.Danger:
                ship.Shield = 0;
                AddTutorialRock(ship, 560, 45, MonsterKind.Moth);
                break;
            case TutorialStep.Moth when _monsters.Count == 0: // The rock with the moth was skipped.
                AddMonster(MonsterKind.Moth, ship.X + Math.Cos(ship.Angle) * 300, WrapMath.Wrap(ship.Y + Math.Sin(ship.Angle) * 300, Height), random!);
                break;
            case TutorialStep.Heal:
                ship.Wear(0.6);
                ship.Coins = Math.Max(ship.Coins, 20);
                break;
            case TutorialStep.Skill:
                _skillUses = 0;
                break;
            case TutorialStep.Base:
                ship.SelectWeapon(Weapon.Basic); // Missiles don't aim at bases.
                AllBases[1].Weaken(WeakBase);
                break;
        }
    }

    /// <summary>The hero can be changed at any time, and each one gets its tries in the lesson about skills.</summary>
    private bool PickTutorialHero(Ship ship, Hero hero)
    {
        if (!_entered || _step == TutorialStep.Done || !Enum.IsDefined(hero)) return false;
        var isNew = ship.Hero != hero;
        ship.Hero = hero;
        ship.Wear(1); // Some have less health.
        if (isNew) ship.HurrySkill(0);
        if (_step == TutorialStep.Skill && isNew)
        {
            _rocks.Clear();
            _monsters.Clear();
            _pickups.Clear();
            GoTo(TutorialStep.Skill);
        }
        if (_step == TutorialStep.Hero) GoTo(TutorialStep.Skill);
        return true;
    }

    /// <summary>Some skills need gold, a rock or a monster nearby.</summary>
    private void GiveSkillSomethingToDo(Ship ship)
    {
        if (ship.Hero == Hero.Bulk) ship.Shield = Math.Min(ship.Shield, 50); // A full one has no room for more.
        if (ship.Hero == Hero.Flint && _rocks.All(r => r.ThrownBy is not null)) AddTutorialRock(ship, 300, 0);
        if (ship.Hero == Hero.Wilma && _monsters.Count == 0) AddMonster(MonsterKind.Moth, ship.X + Math.Cos(ship.Angle) * 300, WrapMath.Wrap(ship.Y + Math.Sin(ship.Angle) * 300, Height), random!);
        if (ship.Hero != Hero.Magda || _pickups.Count > 0) return;
        for (var i = -1; i <= 1; i++)
            AddGold(WrapMath.Wrap(ship.X + Math.Cos(ship.Angle + i * 0.3) * 450, Width), WrapMath.Wrap(ship.Y + Math.Sin(ship.Angle + i * 0.3) * 450, Height));
    }

    private void AddGold(double x, double y) => _pickups.Add(new Pickup(_nextPickupId++, PickupKind.Coin, GoldValue, x, y, 0, 0) { Stays = true });

    /// <summary>In front of the ship if there is room, and drifting towards it.</summary>
    private void AddTutorialRock(Ship ship, double away, double speed, MonsterKind? hides = null)
    {
        const int places = 24;
        var angle = Enumerable.Range(0, places).Select(i => ship.Angle + (i + 1) / 2 * (i % 2 == 0 ? 1 : -1) * 2 * Math.PI / places)
            .First(a => Room(AllBases[0], ship.X + Math.Cos(a) * away, ship.Y + Math.Sin(a) * away) > 110);
        var (dirX, dirY) = (Math.Cos(angle), Math.Sin(angle));
        _rocks.Add(new Rock(_nextRockId++, 1, WrapMath.Wrap(ship.X + dirX * away, Width), WrapMath.Wrap(ship.Y + dirY * away, Height), -dirX * speed, -dirY * speed) { Hides = hides });
    }

    /// <summary>Rocks split twice, slowly, and always leave gold while it is needed.</summary>
    private void BreakTutorialRocks(Random random)
    {
        var broken = _rocks.Where(r => !r.Alive).ToList();
        _rocks.RemoveAll(r => !r.Alive);
        foreach (var rock in broken)
        {
            if (rock.Hides is { } hidden) AddMonster(hidden, rock.X, rock.Y, random);
            if (_step == TutorialStep.Shoot) AddGold(rock.X, rock.Y);
            if (rock.Size >= 2 || rock.Passing) continue;
            foreach (var piece in rock.Split(() => _nextRockId++, random, Width, Height))
            {
                piece.VelocityX *= 0.5;
                piece.VelocityY *= 0.5;
                _rocks.Add(piece);
            }
        }
    }
}
