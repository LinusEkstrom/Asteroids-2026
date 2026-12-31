namespace Asteroids.Server.Game;

/// <summary>The game rules. Knows nothing about networking and is not thread-safe; GameHost does the locking.</summary>
/// <param name="random">Decides where rocks appear. Leave it out for a predictable world without rocks.</param>
/// <param name="rules">Leave it out to play without matches, where the game never ends and bases can't be damaged.</param>
public sealed partial class World(double width, double height, Random? random = null, MatchRules? rules = null)
{
    public const int MaxShips = 8;
    public const double WaveDelay = 3.0; // seconds until the next wave when all rocks are gone
    public const double WaveTime = 60.0; // and when they aren't
    /// <summary>Counted in huge rocks, so that waves that overlap don't fill the world.</summary>
    private const double MaxRocks = 13;
    private const double SafeDistance = 350; // Kept free around rocks that appear.
    private const int MaxRocksPerWave = 12;

    private readonly List<Ship> _ships = [];
    private readonly List<Shot> _shots = [];
    private readonly List<Beam> _beams = [];
    private readonly List<Rock> _rocks = [];
    private readonly List<Pickup> _pickups = [];
    private int _nextId = 1;
    private int _nextRockId = 1;
    private int _nextPickupId = 1;
    private double _untilWave = WaveDelay;
    /// <summary>Larger worlds have more rocks, but not as many more as there is more space.</summary>
    private readonly double _rockScale = Math.Max(1, Math.Sqrt(width * height / (3200 * 1800)));

    public double Width { get; } = width;
    public double Height { get; } = height;
    public IReadOnlyList<Ship> Ships => _ships;
    public IReadOnlyList<Shot> Shots => _shots;
    public IReadOnlyList<Beam> Beams => _beams;
    public IReadOnlyList<Rock> Rocks => _rocks;
    public IReadOnlyList<Pickup> Pickups => _pickups;
    public int Wave { get; private set; }
    public double NextWaveIn => Math.Max(0, _untilWave);

    /// <summary>One in the middle of each half.</summary>
    public IReadOnlyList<HomeBase> AllBases { get; } = [new(0, width / 4, height / 2), new(1, width * 3 / 4, height / 2)];
    /// <summary>Those that are there now. The other base only comes at the end of a tutorial.</summary>
    public IReadOnlyList<HomeBase> Bases => _isTutorial && _step < TutorialStep.Base ? _ownBase ??= [AllBases[0]] : AllBases;
    private IReadOnlyList<HomeBase>? _ownBase;

    /// <summary>Goes up by one with every match.</summary>
    public int MatchNumber { get; private set; }
    public MatchPhase Phase { get; private set; } = MatchPhase.Playing;
    /// <summary>The team that won, or null after a draw and until a match has ended.</summary>
    public int? Winner { get; private set; }
    private double _phaseTime;

    /// <summary>Seconds left of this phase.</summary>
    public double PhaseLeft => rules is null ? 0 : Math.Max(0, LengthOf(rules, Phase) - _phaseTime);
    /// <summary>Seconds until bases can be damaged.</summary>
    public double BaseSafeFor => rules is null || Phase == MatchPhase.Results ? 0
        : Math.Max(0, rules.BaseSafe - (Phase == MatchPhase.Playing ? _phaseTime : 0));
    public bool BaseSales => rules is not null && (Phase == MatchPhase.Opening || Phase == MatchPhase.Playing && _phaseTime < rules.BaseSalesEnd);

    /// <summary>The team that everyone is in, if the other one is empty. Then they defend their base against the rocks.</summary>
    public int? OnlySide => !_isTutorial && _ships.Count > 0 && _ships.All(s => s.Side == _ships[0].Side) ? _ships[0].Side : null;

    private static double LengthOf(MatchRules rules, MatchPhase phase) => phase switch
    {
        MatchPhase.Opening => rules.Opening,
        MatchPhase.Playing => rules.Length,
        _ => rules.Results,
    };

    private void StartMatch(MatchRules rules)
    {
        MatchNumber++;
        (Phase, _phaseTime, Winner) = (MatchPhase.Opening, 0, null);
        _shots.Clear();
        _beams.Clear();
        _rocks.Clear();
        _pickups.Clear();
        _holes.Clear();
        _monsters.Clear();
        ForgetStation();
        (Wave, _untilWave) = (0, WaveDelay);
        (_untilRay, _krakens, _gulperCame) = (0, 0, false);
        foreach (var home in AllBases) home.Reset();
        foreach (var ship in _ships) ship.Reset(rules.StartCoins);
        foreach (var ship in _ships) PlaceInBase(ship);
        if (_isTutorial) StartTutorial();
    }

    private void EndMatch(int? winner)
    {
        (Phase, _phaseTime, Winner) = (MatchPhase.Results, 0, winner);
        _shots.Clear();
        _beams.Clear();
        _holes.Clear();
        foreach (var home in Bases)
        {
            home.Vulnerable = false;
            if (home.Health <= 0) home.Drones.Reset(); // They go with their base.
        }
        foreach (var ship in _ships) ship.Ready = false;
    }

    private void StepMatch(MatchRules rules, double seconds)
    {
        _phaseTime += seconds;
        switch (Phase)
        {
            case MatchPhase.Opening when PhaseLeft <= 0:
                (Phase, _phaseTime) = (MatchPhase.Playing, 0);
                break;
            case MatchPhase.Playing:
                var only = OnlySide;
                foreach (var home in Bases)
                {
                    home.Vulnerable = _phaseTime >= rules.BaseSafe && (only is null || only == home.Side);
                    home.WeakFor = Math.Max(0, home.WeakFor - seconds);
                    home.Step(seconds);
                }
                if (Bases.FirstOrDefault(home => home.Health <= 0) is { } destroyed) EndMatch(1 - destroyed.Side);
                else if (PhaseLeft <= 0) EndMatch(only ?? Best());
                break;
            case MatchPhase.Results when PhaseLeft <= 0 || _ships.All(s => s.Ready || IsComputer(s)):
                StartMatch(rules);
                break;
        }
    }

    /// <summary>The side whose base has the most left, health first, or null when they are equal.</summary>
    private int? Best()
    {
        var order = (Bases[0].Health, Bases[0].Shield).CompareTo((Bases[1].Health, Bases[1].Shield));
        return order == 0 ? null : order > 0 ? 0 : 1;
    }

    /// <summary>Buys something for a ship, or for its base.</summary>
    public bool Buy(Ship ship, ShopItem item) =>
        Phase != MatchPhase.Results && (!_isTutorial || item is ShopItem.HomingMissile or ShopItem.Repair) && Shop.TryBuy(ship, item, BaseSales ? Bases[ship.Side] : null);

    /// <summary>
    /// Adds a player to the wanted team if it has room, or else to the smaller one.
    /// The player takes over a computer ship when there is no free place, and starts in the base with all that it has. Returns null when players have all places.
    /// </summary>
    public Ship? AddShip(int? wantedSide = null)
    {
        if (!HasRoom(0) && !HasRoom(1)) return null;
        // Computer ships in places that players can take don't make a team larger.
        int SizeOf(int side) => !HasRoom(side) ? int.MaxValue : FillsPlaces ? PlayersIn(side) : _ships.Count(s => s.Side == side);
        var side = wantedSide is 0 or 1 && HasRoom(wantedSide.Value) ? wantedSide.Value : SizeOf(0) <= SizeOf(1) ? 0 : 1;
        if (FillsPlaces)
        {
            if (_ships.Count(s => s.Side == side) >= TeamSize && _pilots.FindLast(p => p.Ship.Side == side) is { } pilot)
            {
                _pilots.Remove(pilot);
                pilot.Ship.HandOver();
                if (pilot.Ship.Alive) PlaceInBase(pilot.Ship);
                return pilot.Ship;
            }
        }
        else if (_ships.Count >= MaxShips && !RemoveComputer(_pilots.Count(p => p.Ship.Side == 0) > _pilots.Count(p => p.Ship.Side == 1) ? 0 : 1))
            return null;

        // The first player starts a new match, whatever was left of the last one.
        if (rules is not null && Players == 0) StartMatch(rules);
        var ship = NewShip(side);
        FillWithComputers();
        return ship;
    }

    private Ship NewShip(int side)
    {
        var color = Enumerable.Range(0, MaxShips).First(c => _ships.All(s => s.Color != c));
        // Preferably a hero that the team doesn't have yet.
        var hero = Enumerable.Range(0, HeroClass.Count).OrderBy(h => _ships.Count(s => s.Side == side && (int)s.Hero == h)).ThenBy(_ => random?.Next() ?? 0).First();
        var ship = new Ship(_nextId++, color, side) { Hero = (Hero)hero };
        if (rules is not null) ship.Reset(rules.StartCoins);
        _ships.Add(ship);
        PlaceInBase(ship);
        return ship;
    }

    /// <summary>Gives a ship another color, unless that color doesn't exist or another player has it.</summary>
    public bool TrySetColor(Ship ship, int color)
    {
        if (color is < 0 or >= MaxShips) return false;
        if (_ships.Find(s => s != ship && s.Color == color) is { } other)
        {
            // Computers don't mind, so they swap.
            if (!IsComputer(other)) return false;
            other.Color = ship.Color;
        }
        ship.Color = color;
        return true;
    }

    /// <summary>Changes hero, until the ship has left its base in this match.</summary>
    public bool SetHero(Ship ship, Hero hero)
    {
        if (_isTutorial) return PickTutorialHero(ship, hero);
        if (!Enum.IsDefined(hero) || !ship.CanPickHero && rules is not null) return false;
        ship.Hero = hero;
        return true;
    }

    private readonly List<BlackHole> _holes = [];
    public IReadOnlyList<BlackHole> Holes => _holes;

    /// <summary>Uses the hero's big skill. Returns false when it isn't ready, or not learned yet.</summary>
    public bool UseBigSkill(Ship ship)
    {
        if (Phase != MatchPhase.Playing || !ship.Alive || ship.InBase || ship.BigReadyIn > 0 || ship.HeroLevel < HeroLevels.BigSkill) return false;
        var (dirX, dirY) = (Math.Cos(ship.Angle), Math.Sin(ship.Angle));
        switch (ship.Hero)
        {
            case Hero.Vega: ship.GhostFor = HeroClass.GhostSeconds; break;
            case Hero.Bulk: ship.UmbrellaFor = HeroClass.UmbrellaSeconds; break;
            case Hero.Magda:
                _holes.Add(new BlackHole(ship.Side, WrapMath.Wrap(ship.X + dirX * HeroClass.HoleAhead, Width), WrapMath.Wrap(ship.Y + dirY * HeroClass.HoleAhead, Height)));
                break;
            case Hero.Flint: ThrowShower(ship); break;
            default: CharmMonster(ship); break;
        }
        ship.SkillUsed(big: true);
        return true;
    }

    private void ThrowShower(Ship ship)
    {
        for (var i = 0; i < HeroClass.ShowerRocks; i++)
        {
            var share = (i + 0.5) / HeroClass.ShowerRocks * 2 - 1; // From one side to the other.
            var angle = ship.Angle + share * HeroClass.ShowerSpread;
            var (dirX, dirY) = (Math.Cos(angle), Math.Sin(angle));
            // Not all in a line, so that it looks like rain.
            var away = ship.Radius + 26 + i * 5 % 8 * 11;
            var speed = HeroClass.ThrowSpeed * (0.8 + i * 3 % 8 * 0.04);
            var rock = new Rock(_nextRockId++, 2, WrapMath.Wrap(ship.X + dirX * away, Width), WrapMath.Wrap(ship.Y + dirY * away, Height), 0, 0) { Passing = true };
            rock.Throw(ship, ship.VelocityX + dirX * speed, ship.VelocityY + dirY * speed, HeroClass.ShowerDamage);
            _rocks.Add(rock);
        }
    }

    /// <summary>Drags rocks and opponents towards the middle of each black hole.</summary>
    private void PullIntoHoles(double seconds)
    {
        const double pull = 950, ships = 640; // units per second, per second
        foreach (var hole in _holes)
        {
            hole.Age += seconds;
            foreach (var rock in _rocks.Where(r => r.Alive && r.ThrownBy is null))
            {
                var (dx, dy) = (WrapMath.Delta(rock.X, hole.X, Width), WrapMath.Delta(rock.Y, hole.Y, Height));
                var distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance > HeroClass.HoleRange || distance < 1) continue;
                if (hole.Age >= HeroClass.HoleSeconds) rock.Calm();
                // Slower near the middle, so that they gather there instead of flying through.
                var (wantX, wantY) = (dx / distance * Math.Min(380, distance * 3), dy / distance * Math.Min(380, distance * 3));
                var (needX, needY) = (wantX - rock.VelocityX, wantY - rock.VelocityY);
                var need = Math.Max(1, Math.Sqrt(needX * needX + needY * needY));
                var step = Math.Min(need, pull * seconds);
                rock.VelocityX += needX / need * step;
                rock.VelocityY += needY / need * step;
            }
            foreach (var ship in _ships.Where(s => s.Solid && s.Side != hole.Side))
            {
                var (dx, dy) = (WrapMath.Delta(ship.X, hole.X, Width), WrapMath.Delta(ship.Y, hole.Y, Height));
                var distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance > HeroClass.HoleRange || distance < 1) continue;
                var force = ships * Math.Min(1, distance / 60);
                ship.VelocityX += dx / distance * force * seconds;
                ship.VelocityY += dy / distance * force * seconds;
            }
        }
        _holes.RemoveAll(hole => hole.Age >= HeroClass.HoleSeconds);
    }

    /// <summary>Rocks bounce off an umbrella, and thrown ones from the other team break against it.</summary>
    private void KeepOff(Umbrella umbrella, Rock rock)
    {
        if (!umbrella.Solid || !rock.Alive || rock.ThrownBy?.Side == umbrella.Owner.Side) return;
        var (dx, dy) = (WrapMath.Delta(umbrella.X, rock.X, Width), WrapMath.Delta(umbrella.Y, rock.Y, Height));
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var least = umbrella.Radius + rock.Radius;
        if (distance >= least) return;
        if (rock.ThrownBy is not null)
        {
            rock.TakeDamage(double.MaxValue);
            return;
        }
        var (nx, ny) = distance > 0 ? (dx / distance, dy / distance) : (1.0, 0.0);
        rock.X = WrapMath.Wrap(umbrella.X + nx * least, Width);
        rock.Y = WrapMath.Wrap(umbrella.Y + ny * least, Height);
        var inwards = -(rock.VelocityX * nx + rock.VelocityY * ny);
        if (inwards <= 0) return;
        rock.VelocityX += 1.8 * inwards * nx;
        rock.VelocityY += 1.8 * inwards * ny;
    }

    private IEnumerable<Umbrella> Umbrellas => _ships.Where(s => s.UmbrellaFor > 0 && s.Alive).Select(s => new Umbrella(s));

    /// <summary>Gives experience to a ship, and half as much to teammates nearby.</summary>
    private void Teach(Ship ship, int experience)
    {
        ship.Learn(experience);
        foreach (var friend in _ships.Where(s => s != ship && s.Side == ship.Side && s.Alive && Room(s, ship.X, ship.Y) < HeroLevels.ShareRange))
            friend.Learn((int)Math.Ceiling(experience / 2.0));
    }

    /// <summary>Uses the hero's skill. Returns false, and starts no wait, when it isn't ready or would do nothing.</summary>
    public bool UseSkill(Ship ship)
    {
        if (Phase != MatchPhase.Playing || !ship.Alive || ship.InBase || ship.SkillReadyIn > 0) return false;
        var worked = ship.Hero switch
        {
            Hero.Vega => Dash(ship),
            Hero.Bulk => PackShield(ship),
            Hero.Magda => PullPickups(ship),
            Hero.Flint => ThrowRock(ship),
            _ => Whistle(ship),
        };
        if (worked) ship.SkillUsed();
        return worked;
    }

    /// <summary>Freezes monsters and slows down opponents nearby. Monsters that somebody else has charmed freeze too, but not those that are too strong.</summary>
    private bool Whistle(Ship ship)
    {
        var monsters = _monsters.Where(m => m is { Alive: true, WakesIn: <= 0 } && m.Friend?.Side != ship.Side
            && m.Parts.Any(p => Room(p, ship.X, ship.Y) < HeroClass.WhistleRange)).ToList();
        var opponents = _ships.Where(s => s.Side != ship.Side && s.Solid && Room(s, ship.X, ship.Y) < HeroClass.WhistleRange).ToList();
        var worked = opponents.Count > 0;
        foreach (var monster in monsters)
        {
            var seconds = Taming.FreezeSeconds(ship.HeroLevel, monster.Level);
            if (seconds > 0) monster.Freeze(seconds);
            else monster.Resist();
            worked |= seconds > 0;
        }
        foreach (var opponent in opponents) opponent.SlowFor = HeroClass.SlowSeconds;
        return worked;
    }

    /// <summary>The nearest wild monster that isn't too strong becomes a friend. A swarm of moths comes along together.</summary>
    private void CharmMonster(Ship ship)
    {
        double Away(Monster m) => m.Parts.Min(p => Room(p, ship.X, ship.Y));
        var near = _monsters.Where(m => m is { Alive: true, WakesIn: <= 0, Friend: null } && Away(m) < HeroClass.CharmRange).ToList();
        var nearest = near.Where(m => Taming.CharmSeconds(ship.HeroLevel, m.Level) > 0).MinBy(Away);
        foreach (var monster in near.Where(m => Taming.CharmSeconds(ship.HeroLevel, m.Level) <= 0)) monster.Resist();
        List<Monster> friends = nearest switch
        {
            null => [.. Enumerable.Range(0, HeroClass.CalledMoths).Select(i => AddMonster(MonsterKind.Moth,
                ship.X + 90 * Math.Cos(i * 2.1), WrapMath.Wrap(ship.Y + 90 * Math.Sin(i * 2.1), Height), random ?? new Random(i)))],
            GlowMoth => [.. near.Where(m => m is GlowMoth)],
            _ => [nearest],
        };
        foreach (var friend in friends) friend.Charm(ship, Taming.CharmSeconds(ship.HeroLevel, friend.Level));
    }

    private static bool Dash(Ship ship)
    {
        ship.Dash();
        return true;
    }

    private bool PackShield(Ship ship)
    {
        var friends = _ships.Where(s => s.Side == ship.Side && s is { Alive: true, Shield: < Ship.MaxShield } && Room(s, ship.X, ship.Y) < HeroClass.PackRange).ToList();
        foreach (var friend in friends) friend.AddShield(HeroClass.PackShield);
        return friends.Count > 0;
    }

    private bool PullPickups(Ship ship)
    {
        var near = _pickups.Where(p => CanPull(ship, p)).ToList();
        foreach (var pickup in near) pickup.PullTo(ship);
        return near.Count > 0;
    }

    /// <summary>Whether a pickup is in front of Magda, and near enough.</summary>
    internal bool CanPull(Ship ship, Pickup pickup)
    {
        if (!pickup.IsUsefulTo(ship) || Room(ship, pickup.X, pickup.Y) >= HeroClass.PullRange) return false;
        var direction = Math.Atan2(WrapMath.Delta(ship.Y, pickup.Y, Height), WrapMath.Delta(ship.X, pickup.X, Width));
        return Math.Abs(Math.IEEERemainder(direction - ship.Angle, 2 * Math.PI)) <= HeroClass.PullSpread;
    }

    private bool ThrowRock(Ship ship)
    {
        var rock = _rocks.Where(r => r.Alive && r.ThrownBy is null && Room(r, ship.X, ship.Y) < HeroClass.GrabRange).MinBy(r => Room(r, ship.X, ship.Y));
        if (rock is null) return false;
        var (dirX, dirY) = (Math.Cos(ship.Angle), Math.Sin(ship.Angle));
        var away = ship.Radius + rock.Radius + 6;
        rock.X = WrapMath.Wrap(ship.X + dirX * away, Width);
        rock.Y = WrapMath.Wrap(ship.Y + dirY * away, Height);
        rock.Throw(ship, ship.VelocityX + dirX * HeroClass.ThrowSpeed, ship.VelocityY + dirY * HeroClass.ThrowSpeed);
        return true;
    }

    /// <summary>A thrown rock breaks against opponents, and passes through the team that threw it.</summary>
    private void HitWithThrown(Rock rock, Ship thrower)
    {
        if (!rock.Alive) return;
        ITarget? hit = _ships.Find(s => s.Side != thrower.Side && s.Solid && Room(s, rock.X, rock.Y) < rock.Radius);
        hit ??= _monsters.Where(m => m.Alive).SelectMany(m => m.Parts).FirstOrDefault(p => p.Team != thrower.Side && Room(p, rock.X, rock.Y) < rock.Radius);
        hit ??= StationTargets.Concat(Drones.Where(d => d.Solid && d.Team != thrower.Side)).FirstOrDefault(t => Room(t, rock.X, rock.Y) < rock.Radius);
        if (hit is null) return;
        Crashed(hit, rock, HeroClass.ThrowSpeed);
        hit.TakeDamage(rock.ThrownDamage, thrower);
        rock.TakeDamage(double.MaxValue, thrower);
    }

    /// <summary>Takes a player out of the game. While others play, a computer takes over the ship as it is.</summary>
    public void RemoveShip(Ship ship, bool mayReturn = false)
    {
        if (FillsPlaces && Players > 1 && !IsComputer(ship))
        {
            (ship.Name, ship.Input, ship.Help, ship.TakenOver) = ("", default, default, true);
            // Others who join get the last one, so a ship that its player may come back for goes first.
            _pilots.Insert(mayReturn ? 0 : _pilots.Count, new ComputerPilot(ship, random ?? new Random(_nextId)));
            return;
        }
        _ships.Remove(ship);
        if (Players > 0)
        {
            FillWithComputers();
            return;
        }
        // Computers don't play on their own. They come back with the next player.
        foreach (var pilot in _pilots) _ships.Remove(pilot.Ship);
        _pilots.Clear();
    }

    /// <summary>Gives a player who left the same ship back, or returns false when somebody else has it or its place.</summary>
    public bool TakeBack(Ship ship, bool isSameMatch)
    {
        if (_pilots.Find(p => p.Ship == ship) is { } pilot) _pilots.Remove(pilot);
        else if (_ships.Contains(ship) || !HasRoom(ship.Side) || !FillsPlaces && _ships.Count >= MaxShips) return false;
        else
        {
            if (_ships.Exists(s => s.Color == ship.Color)) ship.Color = Enumerable.Range(0, MaxShips).First(c => _ships.All(s => s.Color != c));
            if (!isSameMatch && rules is not null) ship.Reset(rules.StartCoins);
            _ships.Add(ship);
            if (ship.Alive) PlaceInBase(ship);
            BalanceComputers();
        }
        (ship.Input, ship.TakenOver) = (default, false);
        return true;
    }

    private readonly List<ComputerPilot> _pilots = [];
    private readonly int[] _wantedComputers = [0, 0];

    public Difficulty Difficulty { get; private set; } = Difficulty.Easy;

    /// <summary>The most players in a team.</summary>
    public int TeamSize { get; private set; } = MaxShips;
    /// <summary>Whether computer ships take the places that no player has.</summary>
    public bool FillsPlaces { get; private set; }

    /// <summary>Gives both teams the same number of places.</summary>
    public void SetTeams(int size, bool fillPlaces)
    {
        TeamSize = Math.Clamp(size, 1, MaxShips / 2);
        FillsPlaces = fillPlaces;
        _wantedComputers[0] = _wantedComputers[1] = 0;
        BalanceComputers();
    }

    private int PlayersIn(int side) => _ships.Count(s => s.Side == side && !IsComputer(s));
    /// <summary>Whether a player can join this team. Computer ships make room.</summary>
    public bool HasRoom(int side) => PlayersIn(side) < TeamSize;
    private int ComputersFor(int side) => FillsPlaces ? Math.Max(0, TeamSize - PlayersIn(side)) : _wantedComputers[side];

    private void BalanceComputers()
    {
        for (var side = 0; side < 2; side++)
            while (_pilots.Count(p => p.Ship.Side == side) > ComputersFor(side)) RemoveComputer(side);
        FillWithComputers();
    }

    public bool IsComputer(Ship ship) => _pilots.Exists(p => p.Ship == ship);
    private int Players => _ships.Count - _pilots.Count;

    public void SetDifficulty(Difficulty difficulty)
    {
        if (Enum.IsDefined(difficulty)) Difficulty = difficulty;
    }

    /// <summary>Sets how many computer ships a team has, for a world without a team size.</summary>
    public void SetComputers(int side, int count)
    {
        if (side is not (0 or 1)) return;
        _wantedComputers[side] = Math.Clamp(count, 0, Math.Max(0, MaxShips - Players - _wantedComputers[1 - side]));
        BalanceComputers();
    }

    private void FillWithComputers()
    {
        if (Players == 0) return;
        // Take turns, so that both teams get some when there isn't room for all.
        for (var added = true; added;)
        {
            added = false;
            for (var side = 0; side < 2; side++)
            {
                if (_ships.Count >= MaxShips || _pilots.Count(p => p.Ship.Side == side) >= ComputersFor(side)) continue;
                _pilots.Add(new ComputerPilot(NewShip(side), random ?? new Random(_nextId)));
                added = true;
            }
        }
    }

    private bool RemoveComputer(int side)
    {
        if (_pilots.FindLast(p => p.Ship.Side == side) is not { } pilot) return false;
        _pilots.Remove(pilot);
        _ships.Remove(pilot.Ship);
        return true;
    }

    private readonly List<Crash> _crashes = [];
    private readonly Dictionary<(object, object), double> _touching = [];
    private int _nextCrashId = 1;
    public IReadOnlyList<Crash> Crashes => _crashes;

    /// <summary>Remembers a crash, unless it was gentle or the same two have just crashed.</summary>
    /// <param name="speed">How fast they met.</param>
    private void Crashed(ITarget a, ITarget b, double speed)
    {
        if (speed < Crash.LeastSpeed) return;
        var again = _touching.ContainsKey((a, b));
        _touching[(a, b)] = Crash.Pause;
        if (again) return;
        // Where they touch.
        var (dx, dy) = (WrapMath.Delta(a.X, b.X, Width), WrapMath.Delta(a.Y, b.Y, Height));
        var along = a.Radius / Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var weight = a is Rock rock ? rock.Radius / 45 : b is Rock other ? other.Radius / 45 : 1;
        _crashes.Add(new Crash(_nextCrashId++, WrapMath.Wrap(a.X + dx * along, Width), WrapMath.Wrap(a.Y + dy * along, Height),
            Math.Clamp(speed / 400 * Math.Clamp(weight, 0.4, 1.6), 0.12, 1), [.. new[] { a, b }.OfType<Ship>().Select(s => s.Id)]));
    }

    private void ForgetCrashes(double seconds)
    {
        foreach (var crash in _crashes) crash.Age += seconds;
        _crashes.RemoveAll(crash => crash.Age > Crash.Lifetime);
        foreach (var pair in _touching.Keys.ToList())
            if ((_touching[pair] -= seconds) <= 0) _touching.Remove(pair);
    }

    public void Step(double seconds)
    {
        ForgetCrashes(seconds);
        if (_isTutorial) StepTutorial(seconds);
        else if (rules is not null && Players > 0) StepMatch(rules, seconds);
        if (Phase == MatchPhase.Results)
        {
            Drift(seconds);
            return;
        }
        if (Phase == MatchPhase.Playing)
            foreach (var pilot in _pilots) pilot.Steer(this, seconds);
        foreach (var ship in _ships)
        {
            ship.Rest(seconds);
            if (ship.Alive)
            {
                var wasProtected = !ship.Solid;
                ship.Step(seconds, Width, Height);
                foreach (var home in Bases)
                {
                    Crashed(home, ship, home.KeepOut(ship, Width, Height));
                    if (Phase == MatchPhase.Opening) home.KeepIn(ship, Width, Height);
                }
                ship.InBase = Bases.Any(home => home.Shelters(ship, Width, Height));
                ship.NearHome = Bases[ship.Side] is var own && Room(ship, own.X, own.Y) < own.Gun.Class.Range;
                ship.StepRepair(seconds);
                ship.HealWithHelp(HelpFor(ship), seconds);
                ship.StepUpgrade(seconds);
                ship.StepShield(seconds);
                if (!ship.InBase) ship.CanBuyStarters = ship.CanPickHero = false;
                if (wasProtected && ship.Solid && Targets().Any(t => t != ship && t is not Drone && t.Solid && Room(t, ship.X, ship.Y) < ship.Radius))
                    ship.ExtendProtection(seconds);
            }
            else
            {
                ship.InBase = false;
                if (ship.WaitForRespawn(seconds)) PlaceInBase(ship);
            }
        }

        for (var i = 0; i < _ships.Count; i++)
        for (var j = i + 1; j < _ships.Count; j++)
            Crashed(_ships[i], _ships[j], Collisions.Bounce(_ships[i], _ships[j], Width, Height));

        PullIntoHoles(seconds);
        var umbrellas = Umbrellas.ToList();
        foreach (var rock in _rocks)
        {
            rock.Step(seconds, Width, Height);
            foreach (var umbrella in umbrellas) KeepOff(umbrella, rock);
            foreach (var home in Bases)
            {
                var speed = home.KeepOut(rock, Width, Height);
                Crashed(home, rock, speed > 0 ? Math.Max(speed, Crash.LeastSpeed) : 0); // Even slow rocks do damage, so they show too.
                if (speed <= 0 || rules is null) continue;
                if (rock.ThrownBy is not { } by) home.TakeRock(rock.Class.ShipDamage * (OnlySide is null ? rules.RockDamage : rules.RockDamageAlone));
                else if (by.Side != home.Side)
                {
                    home.TakeDamage(rock.ThrownDamage, by);
                    rock.TakeDamage(double.MaxValue, by);
                }
            }
            if (rock.ThrownBy is { } thrower) HitWithThrown(rock, thrower);
            else foreach (var ship in _ships) Crashed(ship, rock, Collisions.Bounce(ship, rock, Width, Height));
        }

        if (random is not null && Phase == MatchPhase.Playing && Players > 0)
        {
            MoveMonsters(random, seconds);
            StepStation(random, seconds);
        }
        MoveShots(seconds);
        foreach (var ship in _ships)
        {
            if (ship.TryFire(seconds) is { } weapon) Fire(ship, WeaponClass.Of(weapon));
        }

        if (rules is not null && Phase == MatchPhase.Playing)
            foreach (var home in Bases)
            {
                FireGun(home, seconds);
                StepDrones(home, seconds);
            }

        MovePickups(seconds);
        foreach (var ship in _ships.Where(s => s.JustDestroyed))
        {
            ship.JustDestroyed = false;
            if (ship.KilledBy is { } killer) Teach(killer, HeroLevels.ForShip);
            ship.KilledBy = null;
            DropCoins(ship);
        }
        if (random is not null && Phase == MatchPhase.Playing) UpdateRocks(random, seconds);
    }

    /// <summary>Behind the results everything floats on, but nothing happens.</summary>
    private void Drift(double seconds)
    {
        foreach (var ship in _ships.Where(s => s.Alive))
        {
            ship.Input = default;
            ship.Step(seconds, Width, Height);
            foreach (var home in Bases) home.KeepOut(ship, Width, Height);
        }
        foreach (var rock in _rocks)
        {
            rock.Step(seconds, Width, Height);
            foreach (var home in Bases) home.KeepOut(rock, Width, Height);
        }
        foreach (var pickup in _pickups) pickup.Step(seconds, Width, Height);
        _pickups.RemoveAll(pickup => pickup.Age >= Pickup.Lifetime);
    }

    private void MoveShots(double seconds)
    {
        foreach (var beam in _beams) beam.Age += seconds;
        _beams.RemoveAll(beam => beam.Age >= Beam.Lifetime);

        ITarget[] targets = [.. Umbrellas, .. Targets(), .. Bases];
        var gone = _shots.Where(shot => !shot.Step(seconds, targets, Width, Height)).ToHashSet();
        _shots.RemoveAll(gone.Contains);
        foreach (var shot in gone) _shots.AddRange(shot.Burst());
    }

    private void Fire(Ship ship, WeaponClass weapon)
    {
        var (dirX, dirY) = (Math.Cos(ship.Angle), Math.Sin(ship.Angle));
        var nose = ship.Radius + 6;
        var x = WrapMath.Wrap(ship.X + dirX * nose, Width);
        var y = WrapMath.Wrap(ship.Y + dirY * nose, Height);

        if (weapon.Shot is { } kind)
        {
            var speed = ShotClass.Of(kind).Speed;
            _shots.Add(new Shot(ship, x, y, ship.VelocityX + dirX * speed, ship.VelocityY + dirY * speed, kind));
            return;
        }

        // A laser goes straight through ships and rocks, so everything along it is hit. Only a base stops it.
        var (stop, wall) = Bases.Select(home => (Along: Collisions.FirstTouch(
            WrapMath.Delta(x, home.X, Width), WrapMath.Delta(y, home.Y, Height),
            dirX * weapon.BeamLength, dirY * weapon.BeamLength, home.Radius) ?? 1, home)).MinBy(touch => touch.Along);
        var length = weapon.BeamLength * stop;
        if (stop < 1) wall.TakeDamage(weapon.BeamDamage * ship.PowerAgainst(wall), ship);
        _beams.Add(new Beam(ship.Color, x, y, ship.Angle, length));
        HitAlong(x, y, dirX * length, dirY * length, weapon.BeamDamage, ship.Side, ship);
    }

    /// <summary>The gun of a base fires by itself at opponents, monsters and rocks that come close, in that order, unless a rock is about to hit the base.</summary>
    private void FireGun(HomeBase home, double seconds)
    {
        const double aboutToHit = 1.5; // seconds
        if (home.Health <= 0 || _isTutorial && home.Side == 0 || OnlySide is { } only && only != home.Side) return;
        double Away(ITarget target) => Room(target, home.X, home.Y) + target.Radius;

        var gun = home.Gun;
        var opponent = _ships.Where(s => s.Side != home.Side && s is { Alive: true, Solid: true, InBase: false }
            && Away(s) < (home.WasJustHitBy(s) ? BaseGun.AnswerRange : gun.Class.Range)).MinBy(Away);
        // Those on their way to the base before those that will pass.
        var (rock, hitsIn) = _rocks.Where(r => r.Alive && Away(r) < gun.Class.Range).Select(r => (Rock: r, HitsIn: home.HitsIn(r, Width, Height)))
            .OrderBy(r => r.HitsIn).ThenBy(r => Away(r.Rock)).FirstOrDefault((null!, double.MaxValue));
        var monster = _monsters.SelectMany(m => m.Parts).Where(p => p.Solid && p.Team != home.Side && Away(p) < gun.Class.Range).MinBy(Away);
        if (hitsIn < aboutToHit) opponent = null;
        (double, double, double, double)? target = opponent is not null ? Seen(opponent, opponent.VelocityX, opponent.VelocityY)
            : monster is not null && hitsIn >= aboutToHit ? Seen(monster, monster.Monster.VelocityX, monster.Monster.VelocityY)
            : rock is not null ? Seen(rock, rock.VelocityX, rock.VelocityY) : null;
        if (gun.Step(seconds, target, Difficulty, random) is not { } angle) return;

        var (dirX, dirY) = (Math.Cos(angle), Math.Sin(angle));
        const double muzzle = HomeBase.Size + 10;
        var beside = gun.NextBarrel();
        var (x, y) = (WrapMath.Wrap(home.X + dirX * muzzle - dirY * beside, Width), WrapMath.Wrap(home.Y + dirY * muzzle + dirX * beside, Height));
        if (gun.Class.Shot is { } kind)
        {
            var speed = ShotClass.Of(kind).Speed;
            _shots.Add(new Shot(null, home.Side, home.Color, x, y, dirX * speed, dirY * speed, kind, gun.Class.Damage));
            return;
        }
        // Long enough for whoever attacks from far away too.
        var length = Math.Max(gun.Class.Range, opponent is null ? 0 : Away(opponent) + 30) - muzzle;
        _beams.Add(new Beam(home.Color, x, y, angle, length));
        HitAlong(x, y, dirX * length, dirY * length, gun.Class.Damage, home.Side, null);

        (double, double, double, double) Seen(ITarget t, double velocityX, double velocityY) =>
            (WrapMath.Delta(home.X, t.X, Width), WrapMath.Delta(home.Y, t.Y, Height), velocityX, velocityY);
    }

    /// <summary>A laser hits all rocks and all ships of the other team in its way.</summary>
    private void HitAlong(double x, double y, double alongX, double alongY, double damage, int side, Ship? by)
    {
        var hurt = new HashSet<Monster>(); // A beam along a whole worm hurts it once.
        foreach (var target in Targets())
        {
            if (!target.Solid || target.Team == side || target is Ship other && UnderUmbrella(other)) continue;
            if (Collisions.FirstTouch(WrapMath.Delta(x, target.X, Width), WrapMath.Delta(y, target.Y, Height), alongX, alongY, target.Radius + 2) is not null
                && (target is not MonsterPart part || hurt.Add(part.Monster)))
                target.TakeDamage(damage * (by?.PowerAgainst(target) ?? 1), by);
        }
    }

    internal bool UnderUmbrella(Ship ship) => Umbrellas.Any(u => u.Owner.Side == ship.Side && Room(ship, u.X, u.Y) < u.Radius);

    /// <summary>What the player wants, but no more than the difficulty allows. The tutorial always gives the most.</summary>
    public HelpLevel HelpFor(Ship ship) => _isTutorial ? HelpLevel.Lots : (HelpLevel)Math.Min((int)ship.Help, (int)Pickup.MostHelp(Difficulty));

    private void MovePickups(double seconds)
    {
        foreach (var pickup in _pickups) pickup.Step(seconds, Width, Height);
        _pickups.RemoveAll(pickup =>
        {
            if (pickup.Taken || pickup.Age >= Pickup.Lifetime) return true;
            // The nearest ship gets it, when several can reach it.
            return _ships.Where(s => s.Alive && Room(s, pickup.X, pickup.Y) < Pickup.ReachOf(HelpFor(s))).OrderBy(s => Room(s, pickup.X, pickup.Y)).Any(pickup.GiveTo);
        });
    }

    /// <summary>A destroyed ship loses half its coins, or less with help, in at most eight pieces that anyone can take.</summary>
    private void DropCoins(Ship ship)
    {
        const int maxPieces = 8;
        var left = Pickup.CoinsLost(ship.Coins, HelpFor(ship));
        ship.Coins -= left;
        for (var piece = 0; left > 0; piece++)
        {
            var value = piece == maxPieces - 1 ? left : left >= 25 ? 25 : left >= 10 ? 10 : Math.Min(left, 5);
            left -= value;
            var angle = piece * 2 * Math.PI / maxPieces;
            _pickups.Add(new Pickup(_nextPickupId++, PickupKind.Coin, value, ship.X, ship.Y, Math.Cos(angle) * 40, Math.Sin(angle) * 40));
        }
    }

    private void UpdateRocks(Random random, double seconds)
    {
        if (Players == 0)
        {
            // Nobody is playing, so the next player starts from the beginning.
            _rocks.Clear();
            _pickups.Clear();
            _monsters.Clear();
            ForgetStation();
            Wave = 0;
            _untilWave = WaveDelay;
            return;
        }

        if (_isTutorial)
        {
            BreakTutorialRocks(random);
            return;
        }

        var broken = _rocks.Where(r => !r.Alive).ToList();
        _rocks.RemoveAll(r => !r.Alive);
        foreach (var rock in broken.Where(r => r.Eaten && r.BrokenBy is not null))
        {
            rock.BrokenBy!.Score += rock.Class.Points;
            rock.BrokenBy.RocksBroken++;
            Teach(rock.BrokenBy, HeroLevels.ForRock[rock.Size]);
        }
        foreach (var rock in broken.Where(r => !r.Passing && !r.Eaten))
        {
            for (var i = rock.Hides switch { null => 0, MonsterKind.Moth => GlowMoth.Swarm, _ => 1 }; i > 0; i--) AddMonster(rock.Hides!.Value, rock.X + i, rock.Y, random);
            foreach (var piece in rock.Split(() => _nextRockId++, random, Width, Height))
            {
                if (piece.Size == 1 && rules is not null && _phaseTime >= rules.Moths && random.NextDouble() < MothChance
                    && _monsters.Count(m => m is GlowMoth) + _rocks.Count(r => r.Hides == MonsterKind.Moth) * GlowMoth.Swarm < MostMoths) piece.Hides = MonsterKind.Moth;
                _rocks.Add(piece);
            }
            if (rock.BrokenBy is { } ship)
            {
                ship.Score += rock.Class.Points;
                ship.RocksBroken++;
                Teach(ship, HeroLevels.ForRock[rock.Size]);
            }
            foreach (var (kind, value) in Pickup.Drops(rock.Class, random, Wave))
            {
                var angle = random.NextDouble() * 2 * Math.PI;
                _pickups.Add(new Pickup(_nextPickupId++, kind, value, rock.X, rock.Y, Math.Cos(angle) * 20, Math.Sin(angle) * 20));
            }
        }

        if (_rocks.Count == 0) _untilWave = Math.Min(_untilWave, WaveDelay);
        _untilWave -= seconds;
        if (_untilWave > 0) return;

        _untilWave = WaveTime;
        Wave++;
        // Each size is worth half of the one before, because that is how rocks split.
        var room = MaxRocks * _rockScale - _rocks.Sum(rock => Math.Pow(0.5, rock.Size));
        var count = Math.Clamp((int)room, 1, (int)(Math.Min(3 + Wave, MaxRocksPerWave) * _rockScale));
        var worms = _monsters.Count(m => m.Kind == MonsterKind.Worm) + _rocks.Count(r => r.Hides == MonsterKind.Worm);
        for (var i = 0; i < count; i++)
        {
            // The first wave with worms always has one, so that everyone gets to meet them.
            var hides = Wave >= FirstWormWave && worms < MostWorms && (Wave == FirstWormWave && i == 0 || random.NextDouble() < WormChance);
            if (hides) worms++;
            _rocks.Add(NewRock(random, hides ? MonsterKind.Worm : null));
        }
    }

    /// <summary>Puts a certain rock in the world, for tests.</summary>
    internal void AddRock(Rock rock) => _rocks.Add(rock);
    internal void AddPickup(Pickup pickup) => _pickups.Add(pickup);

    private const int FirstWormWave = 2;
    private const double WormChance = 0.2; // for each huge rock
    private const double MothChance = 0.1; // for each large rock
    private const int MostMoths = 10;
    private const double RayPause = 60; // seconds after one is destroyed
    private const int MostWorms = 3; // at the same time, hidden ones included

    private readonly List<Monster> _monsters = [];
    private int _nextMonsterId = 1;
    public IReadOnlyList<Monster> Monsters => _monsters;

    internal Monster AddMonster(MonsterKind kind, double x, double y, Random random)
    {
        Monster monster = kind switch
        {
            MonsterKind.Moth => new GlowMoth(_nextMonsterId++, WrapMath.Wrap(x, Width), y, random.NextDouble() * 2 * Math.PI, Difficulty),
            MonsterKind.Ray => new CoinRay(_nextMonsterId++, x, y, random.NextDouble() * 2 * Math.PI, Difficulty),
            MonsterKind.Kraken => new StarKraken(_nextMonsterId++, x, y, Difficulty),
            MonsterKind.Gulper => new GravityGulper(_nextMonsterId++, x, y, Difficulty),
            _ => new Worm(_nextMonsterId++, x, y, random.NextDouble() * 2 * Math.PI, Difficulty),
        };
        _monsters.Add(monster);
        return monster;
    }

    /// <summary>Lets a monster hurt a ship, and shows it as a crash.</summary>
    internal void Bite(Monster monster, Ship ship, double damage)
    {
        Crashed(monster.Parts[0], ship, 260);
        ship.TakeDamage(damage, monster.Friend);
    }

    /// <summary>Brings those that come by the clock and not out of rocks.</summary>
    private void CallMonsters(MatchRules rules, Random random, double seconds)
    {
        if (_monsters.Any(m => m is CoinRay)) _untilRay = RayPause;
        else if (_phaseTime >= rules.Ray && (_untilRay -= seconds) <= 0)
        {
            var (x, y) = SafePlace(random, [.. _ships, .. Bases]);
            AddMonster(MonsterKind.Ray, x, y, random);
        }

        if (!_gulperCame && _phaseTime >= rules.Gulper - GravityGulper.Sleeps)
        {
            _gulperCame = true;
            // In the corner of the world, equally far from both bases and never where the Star Kraken is.
            AddMonster(MonsterKind.Gulper, 0, 0, random);
        }

        var due = _krakens switch { 0 => rules.Kraken, 1 => rules.KrakenAgain, _ => double.MaxValue } - StarKraken.Sleeps;
        if (_phaseTime < due) return;
        _krakens++;
        if (_monsters.Any(m => m is StarKraken)) return; // The first one is still there.
        // Right between the bases, first on one side of the world and then on the other.
        var between = Bases[0].X + WrapMath.Delta(Bases[0].X, Bases[1].X, Width) / 2 + (_krakens == 2 ? Width / 2 : 0);
        AddMonster(MonsterKind.Kraken, WrapMath.Wrap(between, Width), Bases[0].Y, random);
    }
    private double _untilRay;
    private int _krakens;
    private bool _gulperCame;

    /// <summary>The whole team is rewarded for the Star Kraken, and hits the other base twice as hard for a while.</summary>
    private void RewardTeam(int side)
    {
        foreach (var ship in _ships.Where(s => s.Side == side)) ship.Coins += StarKraken.TeamCoins;
        Bases[1 - side].WeakFor = StarKraken.PowerSeconds;
    }

    private void MoveMonsters(Random random, double seconds)
    {
        if (rules is not null) CallMonsters(rules, random, seconds);
        foreach (var monster in _monsters.Where(m => m.Alive)) monster.Step(this, seconds, random);
        foreach (var monster in _monsters.Where(m => !m.Alive))
        {
            var reward = monster.Reward;
            if (monster.KilledBy is { } killer)
            {
                killer.Score += reward.Score;
                killer.MonstersBeaten++;
                Teach(killer, reward.Experience);
                if (monster is StarKraken) RewardTeam(killer.Side);
            }
            if (monster is StarKraken or GravityGulper)
            {
                Burst(monster, reward);
                continue;
            }
            // The coins lie along its body.
            for (var (left, i) = (reward.Coins, 0); left > 0; i++)
            {
                var value = left >= 10 ? 10 : 5;
                left -= value;
                var part = monster.Parts[i * 2 % monster.Parts.Count];
                Drop(PickupKind.Coin, value, part.X, part.Y);
            }
            foreach (var (kind, amount) in Pickup.Loot(reward.Loot, random)) Drop(kind, amount, monster.X, monster.Y);
        }
        _monsters.RemoveAll(m => !m.Alive);

        // Two rings that spread out: power-ups inside, and coins around them.
        void Burst(Monster from, MonsterReward reward)
        {
            var loot = Pickup.Loot(reward.Loot, random).Concat(from is GravityGulper gulper ? gulper.Kept : []).ToList();
            for (var i = 0; i < loot.Count; i++) Fling(loot[i].Kind, loot[i].Value, from, 2 * Math.PI * i / loot.Count, 60);
            var worth = reward.Coins > 250 ? 25 : 10; // Not too many, when it has swallowed a lot.
            var coins = reward.Coins / worth;
            for (var i = 0; i < coins; i++) Fling(PickupKind.Coin, worth, from, 2 * Math.PI * (i + 0.5) / coins, 130);
        }

        void Fling(PickupKind kind, int value, Monster from, double angle, double away) =>
            _pickups.Add(new Pickup(_nextPickupId++, kind, value, WrapMath.Wrap(from.X + Math.Cos(angle) * away, Width), WrapMath.Wrap(from.Y + Math.Sin(angle) * away, Height),
                Math.Cos(angle) * 14, Math.Sin(angle) * 14));

        void Drop(PickupKind kind, int value, double x, double y)
        {
            var angle = random.NextDouble() * 2 * Math.PI;
            _pickups.Add(new Pickup(_nextPickupId++, kind, value, x, y, Math.Cos(angle) * 25, Math.Sin(angle) * 25));
        }
    }

    private Rock NewRock(Random random, MonsterKind? hides)
    {
        var size = RockSize.All[0];
        var (x, y) = SafePlace(random, [.. _ships, .. Bases]);
        var direction = random.NextDouble() * 2 * Math.PI;
        var speed = size.MinSpeed + random.NextDouble() * (size.MaxSpeed - size.MinSpeed);
        return new Rock(_nextRockId++, 0, x, y, Math.Cos(direction) * speed, Math.Sin(direction) * speed) { Hides = hides };
    }

    /// <summary>A random place far from the things to avoid, or the best of many tries when the world is crowded.</summary>
    private (double X, double Y) SafePlace(Random random, IReadOnlyCollection<ITarget> avoid)
    {
        (double X, double Y) best = default;
        var most = double.MinValue;
        for (var tries = 0; tries < 200 && most < SafeDistance; tries++)
        {
            var (x, y) = (random.NextDouble() * Width, random.NextDouble() * Height);
            var room = avoid.Where(t => t.Solid).Select(t => Room(t, x, y)).DefaultIfEmpty(double.MaxValue).Min();
            if (room > most) (best, most) = ((x, y), room);
        }
        return best;
    }

    private ITarget[] Targets() => [.. _ships, .. _rocks, .. _monsters.SelectMany(m => m.Parts), .. StationTargets, .. Drones];

    internal double Room(ITarget target, double x, double y)
    {
        var dx = WrapMath.Delta(target.X, x, Width);
        var dy = WrapMath.Delta(target.Y, y, Height);
        return Math.Sqrt(dx * dx + dy * dy) - target.Radius;
    }

    /// <summary>Puts a ship near the edge of its base, pointing out, as far as possible from the others in there.</summary>
    private void PlaceInBase(Ship ship)
    {
        const int places = 12;
        const double fromMiddle = HomeBase.Size - 38;
        var home = Bases[ship.Side];
        var others = _ships.Where(s => s != ship && s.Alive).ToList();
        var first = random?.Next(places) ?? 0;
        var best = Enumerable.Range(first, places)
            .Select(i => i * 2 * Math.PI / places)
            .Select(angle => (Angle: angle, X: home.X + Math.Cos(angle) * fromMiddle, Y: home.Y + Math.Sin(angle) * fromMiddle))
            .MaxBy(place => others.Select(s => Room(s, place.X, place.Y)).DefaultIfEmpty(0).Min());
        ship.PlaceInBase(best.X, best.Y, WrapMath.Delta(0, best.Angle, 2 * Math.PI));
    }

    /// <summary>Changes team. The ship moves to the other base and keeps what it has, damage included.</summary>
    public void ChangeSide(Ship ship, int side)
    {
        if (side == ship.Side || side is not (0 or 1) || !HasRoom(side)) return;
        ship.Side = side;
        if (ship.Alive) PlaceInBase(ship);
        if (FillsPlaces) BalanceComputers();
    }
}
