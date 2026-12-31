using System.Threading.Channels;
using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>One connected browser: its ship, and the messages waiting to be sent to it.</summary>
/// <param name="tab">A secret that the browser tab made up, so that it can come back to its ship. Null for none.</param>
public sealed class Player(Ship ship, Visitor visitor, string? tab = null)
{
    public Visitor Visitor { get; } = visitor;
    public string? Tab { get; } = tab;
    /// <summary>Gets a reason when this player is out of the game: "removed" by the first player, or "moved" to another connection.</summary>
    public TaskCompletionSource<string> Removed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Ship Ship { get; } = ship;
    /// <summary>The last match whose score has been handed in for the high scores.</summary>
    public int ScoredMatch { get; set; }
    /// <summary>The id of the account that the statistics are for, or null for somebody who hasn't logged in.</summary>
    public string? Account { get; set; }
    /// <summary>The score that was handed in when this player left, to take back if they return to the same match.</summary>
    public HighScore? LeftWith { get; set; }
    /// <summary>What the statistics already have of this match, because the player left it before and came back.</summary>
    public (int Match, string Account, MatchResult Result)? Counted { get; set; }

    // A slow connection skips old states instead of holding up the game for everyone else.
    public Channel<byte[]> Outbox { get; } = Channel.CreateBounded<byte[]>(
        new BoundedChannelOptions(8) { FullMode = BoundedChannelFullMode.DropOldest });
}

/// <summary>What a player chooses for a new game.</summary>
/// <param name="TeamSize">Places in each team.</param>
/// <param name="Difficulty">How good computer ships, monsters and base guns are.</param>
/// <param name="Computers">Whether computer ships take the empty places.</param>
/// <param name="Tutorial">Teaches one new player instead of being an ordinary game.</param>
/// <param name="Listed">Whether strangers can find the game. Otherwise they need the link.</param>
public sealed record GameOptions(WorldSize Size, int TeamSize, Difficulty Difficulty, bool Computers = true, bool Listed = false, bool Tutorial = false)
{
    /// <summary>Numbers come from the browser, so anything that doesn't exist becomes something that does. Level goes from 1, easy, to 5, hard, and computers is 0 for none.</summary>
    public static GameOptions From(int? size, int? teamSize, int? level, int? computers, int? listed = null) => new(
        (WorldSize)Math.Clamp(size ?? 0, 0, 2), Math.Clamp(teamSize ?? 2, 1, World.MaxShips / 2),
        Levels.Of(level ?? 1), computers != 0, listed == 1);
}

/// <summary>A game that people play right now. It is the only place that touches its world.</summary>
public sealed class RunningGame
{
    public const int TickRate = 60;
    private const int TicksPerState = 3; // 20 state messages per second

    private readonly Lock _lock = new();
    private readonly World _world;
    private readonly List<Player> _players = [];
    private readonly GameOptions _options;
    private double _emptyFor;
    private double _untilStart;
    /// <summary>The clock that pages go by. It also runs in the waiting room, where the world stands still, or movement would stutter when the match starts.</summary>
    private long _ticks;

    /// <param name="code">Names the game in links.</param>
    /// <param name="address">Where others on the network reach the server, or null when they can't.</param>
    public RunningGame(string code, GameOptions options, MatchRules rules, string? address, HighScores scores, Visitor? maker = null, Accounts? accounts = null, HeroStatistics? heroes = null)
    {
        if (options.Tutorial) rules = World.TutorialRules;
        Maker = maker ?? Visitor.Here;
        (_accounts, _heroes) = (accounts, heroes);
        (Code, _options, _address, _scores, _untilStart) = (code, options, address, scores, rules.Waiting);
        var (width, height) = options.Tutorial ? (World.TutorialWidth, World.TutorialHeight) : WorldSizes.Of(options.Size);
        _world = new World(width, height, new Random(), rules);
        if (options.Tutorial) _world.TeachPlayer();
        _world.SetDifficulty(options.Difficulty);
        _world.SetTeams(options.TeamSize, options.Computers);
    }

    private readonly string? _address;
    private readonly HighScores _scores;
    private readonly Accounts? _accounts;
    private readonly HeroStatistics? _heroes;
    public string Code { get; }
    public Visitor Maker { get; }
    public bool IsListed => _options.Listed;
    public bool IsTutorial => _options.Tutorial;
    /// <summary>Whoever made the game gets this, and is the first player again after reloading the page.</summary>
    public string HostKey { get; } = Guid.NewGuid().ToString("N");
    /// <summary>Names the game in the high scores. Everyone can see those, and the code would let them in.</summary>
    public string ScoreId { get; } = Guid.NewGuid().ToString("N")[..8];
    /// <summary>For tests.</summary>
    internal IReadOnlyList<HomeBase> Bases => _world.Bases;
    private readonly HashSet<string> _removed = [];

    /// <summary>Whether the first player has removed someone with this address.</summary>
    public bool HasRemoved(Visitor visitor) { lock (_lock) return _removed.Contains(visitor.Key); }
    /// <summary>Whether players gather for the first match. The world stands still until then.</summary>
    private bool IsWaiting => _untilStart > 0;
    private int Places => 2 * _world.TeamSize;

    /// <summary>Seconds since the last player left, or 0 while someone plays.</summary>
    public double EmptyFor { get { lock (_lock) return _emptyFor; } }

    /// <summary>Adds a player, or returns null when the game is full.</summary>
    /// <param name="tab">Names the browser tab. When it is in the game already, its old connection broke without a goodbye, and the new one takes its place.</param>
    /// <param name="fresh">The player has just picked this team, so no other will do, and an old ship stays behind.</param>
    public Player? Join(int? team, string name, Visitor? visitor = null, string? hostKey = null, string? tab = null, bool fresh = false)
    {
        lock (_lock)
        {
            var old = tab is null ? null : _players.Find(p => p.Tab == tab);
            var away = tab is null ? null : _away.Find(a => a.Player.Tab == tab);
            if (away is not null) _away.Remove(away);
            if (fresh)
            {
                old?.Removed.TrySetResult("moved"); // First, so that its place isn't kept.
                if (old is not null) Leave(old);
                if (away is not null && away.Player.Ship == _paused) StopPause();
                (old, away) = (null, null);
            }
            if (fresh && team is (0 or 1) && !_world.HasRoom(team.Value)) return null;
            if (away is not null && !Return(away)) away = null;
            if (IsTutorial && _players.Count > 0 && old is null) return null; // It is for one.
            if ((old?.Ship ?? away?.Player.Ship ?? _world.AddShip(team)) is not { } ship) return null;
            _away.RemoveAll(a => a.Player.Ship == ship); // Whoever had it before is too late.
            if (ship != _paused) StopPause();
            _paused = null;
            ship.Name = name;
            var player = new Player(ship, visitor ?? Visitor.Here, tab);
            if (old is not null)
            {
                (player.ScoredMatch, player.Counted) = (old.ScoredMatch, old.Counted);
                ship.Input = default;
                if (IsHost(old)) hostKey = HostKey;
                _players.Remove(old);
                old.Removed.TrySetResult("moved");
            }
            if (away is not null) GoOnScoring(player, away.Player);
            var isHost = hostKey == HostKey;
            player.Outbox.Writer.TryWrite(Json.Write(new WelcomeMessage(ship.Id, _world.Width, _world.Height, TickRate,
                [.. _world.AllBases.Select(b => new BaseState(b.Side, b.X, b.Y, HomeBase.Size))], Shop.Prices, Code, _options.Size, _address, ScoreId, isHost ? HostKey : null, IsTutorial)));
            _players.Insert(isHost ? 0 : _players.Count, player);
            _emptyFor = 0;
            if (_players.Count == Places) _untilStart = 0; // Nobody else can come.
            return player;
        }
    }

    public void Leave(Player player)
    {
        lock (_lock)
        {
            if (!_players.Contains(player)) return; // Its tab came back, and the ship may be somebody else's now.
            HandIn(player, ended: false); // Leaving early counts too.
            _players.Remove(player);
            var mayReturn = player.Tab is not null && !player.Removed.Task.IsCompleted;
            if (mayReturn) _away.Add(new(player, _world.MatchNumber));
            // With nobody left the game stands still, so it can wait for its last player just as it is.
            if (mayReturn && _players.Count == 0) _paused = player.Ship;
            else _world.RemoveShip(player.Ship, mayReturn);
        }
    }

    /// <summary>A player who has left, perhaps only to reload the page. The browser tab can have its ship back for a while.</summary>
    private sealed class Away(Player player, int match)
    {
        public Player Player { get; } = player;
        public int Match { get; } = match;
        public double SecondsLeft { get; set; } = Lobby.KeepEmptySeconds;
    }

    private readonly List<Away> _away = [];
    /// <summary>The ship of the last player who left, still in the world, while nobody plays.</summary>
    private Ship? _paused;

    /// <summary>The game goes on without the player that it waited for, who can still come back.</summary>
    private void StopPause()
    {
        if (_paused is { } ship) _world.RemoveShip(ship, mayReturn: true);
        _paused = null;
    }

    private bool Return(Away away)
    {
        var ship = away.Player.Ship;
        ship.Input = default;
        if (ship == _paused) return true;
        // In an empty world a new match has to start.
        return (_players.Count > 0 || _paused is not null) && _world.TakeBack(ship, isSameMatch: away.Match == _world.MatchNumber);
    }

    /// <summary>Leaving handed in the score so far. The match goes on, so that has to be replaced by what the player reaches in the end.</summary>
    private void GoOnScoring(Player player, Player before)
    {
        (player.ScoredMatch, player.Counted) = (before.ScoredMatch, before.Counted);
        if (before.LeftWith is not { } score || score.Match != _world.MatchNumber || _world.Phase == MatchPhase.Results) return;
        _scores.Remove(score with { Account = null });
        player.ScoredMatch = 0;
    }

    /// <summary>The easiest that this match has been, so that nobody gets into a harder list by changing it just before the end.</summary>
    private Difficulty _easiest;
    private int _easiestIn;

    /// <summary>Seconds that this match has lasted.</summary>
    private double _played;

    private void NoteDifficulty()
    {
        if (_world.Phase != MatchPhase.Playing) return;
        // Without computer ships there is less to fight, so that counts as the easiest.
        var now = _world.FillsPlaces ? _world.Difficulty : Difficulty.Easy;
        if (_easiestIn != _world.MatchNumber) _played = 0;
        if (_easiestIn != _world.MatchNumber || now < _easiest) _easiest = now;
        _easiestIn = _world.MatchNumber;
    }

    /// <summary>Offers what a player reached in this match to the high scores and the statistics of the account, once.</summary>
    /// <param name="ended">Whether the match has just ended. Otherwise the player leaves.</param>
    private void HandIn(Player player, bool ended)
    {
        if (IsTutorial || player.ScoredMatch == _world.MatchNumber) return;
        player.ScoredMatch = _world.MatchNumber;
        var ship = player.Ship;
        var account = _accounts?.Find(player.Account); // Null when it has been deleted.
        var score = new HighScore(ship.Name, ship.Color, ship.Score, ship.Kills, _options.Size, _easiest, DateTime.UtcNow, ScoreId, _world.MatchNumber, ship.Id, account?.Provider, account?.Id, ship.Hero);
        _scores.Add(score);
        if (!ended) player.LeftWith = score;
        if (account is not null && (ended || _world.Phase == MatchPhase.Playing)) Count(account.Id, player, ended);
    }

    /// <summary>The accounts that this match has been counted for, and whether they were there at the end.</summary>
    private readonly Dictionary<string, bool> _counted = [];
    private int _countedIn;

    /// <summary>Somebody who reloads the page leaves and comes back, and that is still one match. With two windows open at the end, only one of them counts.</summary>
    private void Count(string account, Player player, bool ended)
    {
        if (_countedIn != _world.MatchNumber) _counted.Clear();
        _countedIn = _world.MatchNumber;
        var again = _counted.TryGetValue(account, out var finished);
        if (finished) return;
        _counted[account] = ended;
        var result = ResultOf(player.Ship, ended);
        // Somebody who got the same ship back goes on from the same numbers, and those from before have been counted.
        var isNew = player.Counted is not { } counted || counted.Match != _world.MatchNumber || counted.Account != account;
        _accounts!.Count(account, isNew ? result : result.Since(player.Counted!.Value.Result), again);
        player.Counted = (_world.MatchNumber, account, result);
    }

    private MatchResult ResultOf(Ship ship, bool ended)
    {
        var outcome = !ended ? MatchOutcome.Left : _world.Winner is not { } winner ? MatchOutcome.Drawn : winner == ship.Side ? MatchOutcome.Won : MatchOutcome.Lost;
        return new(outcome, ship.Score, ship.Kills, ship.Deaths, ship.DamageDone, ship.Flown, _easiest, ship.Hero, ship.BaseDamage, ship.RocksBroken, ship.MonstersBeaten, ship.CoinsFound);
    }

    /// <summary>Only ships that say something about their hero count: there for at least half the match and until its end, with the same pilot, and not just standing still.</summary>
    private void CompareHeroes() => _heroes?.Add([.. _world.Ships.Where(s => !s.TakenOver && s.Flown >= _played / 2 && (s.Score > 0 || s.DamageDone > 0))
        .Select(s => (ResultOf(s, ended: true), _world.IsComputer(s)))]);

    public GameSummary Summarize()
    {
        lock (_lock)
            return new(Code, _players.FirstOrDefault()?.Ship.Name ?? "", _options.Size, _world.Difficulty.Level(), _world.FillsPlaces, _players.Count, Places,
                IsWaiting ? (int)Math.Ceiling(_untilStart) : null);
    }

    /// <summary>The game and who is in it, for someone who thinks of joining.</summary>
    public GameDetails Detail()
    {
        lock (_lock) return new(Summarize(), [.. _world.Ships.Select(s => new ShipSummary(s.Id, s.Name, s.Color, s.Side, s.Hero, _world.IsComputer(s)))], Pickup.MostHelp(_world.Difficulty));
    }

    public void SetInput(Player player, ShipInput input)
    {
        lock (_lock) player.Ship.Input = input;
    }

    public void SelectWeapon(Player player, Weapon weapon)
    {
        lock (_lock) player.Ship.SelectWeapon(weapon);
    }

    public void SetColor(Player player, int color)
    {
        lock (_lock) _world.TrySetColor(player.Ship, color);
    }

    /// <summary>Everyone chooses their own, at any time.</summary>
    public void SetHelp(Player player, HelpLevel help)
    {
        lock (_lock)
            if (Enum.IsDefined(help)) player.Ship.Help = help;
    }

    public void SetHero(Player player, Hero hero)
    {
        lock (_lock) _world.SetHero(player.Ship, hero);
    }

    public void UseSkill(Player player, bool big)
    {
        lock (_lock)
            if (IsWaiting) return;
            else if (big) _world.UseBigSkill(player.Ship);
            else _world.UseSkill(player.Ship);
    }

    public void SetName(Player player, string name)
    {
        lock (_lock) player.Ship.Name = name;
    }

    /// <summary>Changes team, but not during a match, because it moves the ship into the new base and would be a way out of a fight.</summary>
    public void ChangeTeam(Player player, int team)
    {
        lock (_lock)
            if (_world.Phase != MatchPhase.Playing) _world.ChangeSide(player.Ship, team);
    }

    /// <summary>Sets whether computer ships take the empty places. Only the first player can.</summary>
    public void SetComputers(Player player, bool wanted)
    {
        lock (_lock)
            if (IsHost(player)) _world.SetTeams(_options.TeamSize, fillPlaces: wanted);
    }

    /// <summary>Only the first player can.</summary>
    public void SetDifficulty(Player player, Difficulty difficulty)
    {
        lock (_lock)
            if (IsHost(player)) _world.SetDifficulty(difficulty);
    }

    /// <summary>The player who has been here the longest, and that is normally who made the game.</summary>
    private bool IsHost(Player player) => _players.FirstOrDefault() == player;

    /// <summary>Removes a player who spoils the game. Only the first player can. The one who is removed can't come back, unless both share an address.</summary>
    public void Remove(Player by, int ship)
    {
        lock (_lock)
        {
            if (!IsHost(by) || _players.Find(p => p.Ship.Id == ship) is not { } player || player == by) return;
            if (player.Visitor.Key != by.Visitor.Key) _removed.Add(player.Visitor.Key);
            player.Removed.TrySetResult("removed");
        }
    }

    /// <summary>Ends the wait for others. Only the first player can.</summary>
    public void StartNow(Player player)
    {
        lock (_lock)
            if (IsHost(player)) _untilStart = 0;
    }

    public void Buy(Player player, ShopItem item)
    {
        lock (_lock)
            if (!IsWaiting) _world.Buy(player.Ship, item);
    }

    /// <summary>Uses a saved shield or health pickup.</summary>
    public void UseSaved(Player player, PickupKind kind)
    {
        lock (_lock)
            if (_world.Phase != MatchPhase.Results) player.Ship.UseSaved(kind);
    }

    public void SkipStep(TutorialStep step)
    {
        lock (_lock) _world.SkipStep(step);
    }

    public void SetReady(Player player)
    {
        lock (_lock) player.Ship.Ready = true;
    }

    /// <summary>Moves the game one tick on. Nothing happens while nobody plays.</summary>
    public void Advance()
    {
        lock (_lock)
        {
            if (_players.Count == 0)
            {
                _emptyFor += 1.0 / TickRate;
                return;
            }
            foreach (var away in _away) away.SecondsLeft -= 1.0 / TickRate;
            _away.RemoveAll(a => a.SecondsLeft <= 0);
            if (IsWaiting) _untilStart -= 1.0 / TickRate;
            else
            {
                var before = _world.Phase;
                _world.Step(1.0 / TickRate);
                NoteDifficulty();
                if (before == MatchPhase.Playing)
                {
                    _played += 1.0 / TickRate;
                    foreach (var ship in _world.Ships) ship.Flown += 1.0 / TickRate;
                }
                if (_world.Phase == MatchPhase.Results && before != MatchPhase.Results)
                {
                    _players.ForEach(p => HandIn(p, ended: true));
                    CompareHeroes();
                }
            }
            if (++_ticks % TicksPerState != 0) return;

            var state = Json.Write(Describe(_ticks, _world, new(IsWaiting ? Math.Round(_untilStart, 1) : null, _players[0].Ship.Id, _world.TeamSize, _world.FillsPlaces, _world.Difficulty.Level(), Pickup.MostHelp(_world.Difficulty))));
            foreach (var player in _players) player.Outbox.Writer.TryWrite(state);
        }
    }

    private static StationState? Describe(Station? station) => station is null ? null : new(station.X, station.Y,
        Math.Round(station.Shield, 1), station.MaxShield, Math.Round(station.Health, 1), station.MaxHealth, Math.Round(station.ArrivesIn, 1), station.Angry, station.GunAngles.Select(a => Math.Round(a, 3)),
        station.Stingers.Select(Describe));

    private static FighterState Describe(Fighter f) => new(f.Id, Math.Round(f.X, 1), Math.Round(f.Y, 1), Math.Round(f.Angle, 3), Math.Round(f.Health, 1), Fighter.FullHealth);

    private static StateMessage Describe(long tick, World world, RoomState room) => new(tick, world.Wave, Math.Round(world.NextWaveIn, 1),
        new MatchState(world.MatchNumber, world.Phase, Math.Round(world.PhaseLeft, 1), Math.Round(world.BaseSafeFor, 1), world.BaseSales, world.Winner, world.OnlySide), Describe(world.Station),
        [.. world.AllBases.Select(b => new BaseCondition(Math.Round(b.Health, 1), b.FullHealth, Math.Round(b.Shield, 1), HomeBase.MaxShield, Math.Round(b.Healing), Math.Round(b.ShieldComing), b.UnderAttack, b.WorkPaused,
            new GunState(b.Gun.Level, Math.Round(b.Gun.Angle, 3), b.Gun.Class.Range, b.Gun.NextPrice), Math.Round(b.WeakFor, 1),
            new DronesState(b.Drones.Installed, b.Drones.Waiting, Math.Round(b.Drones.NextIn, 1), BaseDrones.Most, BaseDrones.Price, b.Drones.Flying.Where(d => d.Alive).Select(Describe))))],
        room,
        [.. world.Ships.Select(s => new ShipState(s.Id, s.Name, s.Color, s.Level, Math.Round(s.X, 2), Math.Round(s.Y, 2), Math.Round(s.Angle, 4),
            s.Input.Thrust, s.Input.Brake && (s.VelocityX != 0 || s.VelocityY != 0),
            Math.Round(s.Health, 1), s.MaxHealth, Math.Round(s.Shield, 1), Math.Round(s.RespawnIn, 2), Math.Round(s.ProtectedFor, 2),
            s.Score, s.Coins, s.Weapon, s.Ammunition,
            s.Side, s.InBase, s.CanShop, s.UpgradePrice, Math.Round(s.Upgrading, 1), Math.Round(s.ShieldComing, 1), world.IsComputer(s),
            Math.Round(s.DamageDone), s.Kills, s.Deaths, s.CanBuyStarters, s.Ready, s.SavedHealth, s.SavedShield, s.Hero, Math.Round(s.SkillReadyIn, 1), s.DashFor > 0, s.CanPickHero,
            s.Experience, s.HeroLevel, Math.Round(s.BigReadyIn, 1), s.GhostFor > 0, s.UmbrellaFor > 0, Math.Round(s.Repairing, 1), s.SlowFor > 0,
            Math.Round(s.VelocityX, 1), Math.Round(s.VelocityY, 1), Math.Round(s.TopSpeed), Math.Round(s.DashFor, 3), world.HelpFor(s)))],
        [.. world.Shots.Select(s => new ShotState(s.Kind, s.Color, Math.Round(s.X, 2), Math.Round(s.Y, 2),
            Math.Round(s.VelocityX, 1), Math.Round(s.VelocityY, 1), Math.Round(s.Age, 3)))],
        [.. world.Beams.Select(b => new BeamState(b.Color, Math.Round(b.X, 2), Math.Round(b.Y, 2), Math.Round(b.Angle, 4), b.Length, Math.Round(b.Age, 3)))],
        [.. world.Rocks.Select(r => new RockState(r.Id, r.Size, Math.Round(r.X, 1), Math.Round(r.Y, 1),
            Math.Round(r.VelocityX, 1), Math.Round(r.VelocityY, 1), Math.Round(r.Age, 3), r.Health, r.ThrownBy is not null,
            r.Hides is null ? 0 : MonsterSkill.Of(world.Difficulty).Glow, r.Hides ?? 0))],
        [.. world.Pickups.Select(p => new PickupState(p.Id, p.Kind, p.Value, Math.Round(p.X, 1), Math.Round(p.Y, 1),
            Math.Round(p.VelocityX, 1), Math.Round(p.VelocityY, 1), Math.Round(p.Age, 3), p.Level))],
        [.. world.Crashes.Select(c => new CrashState(c.Id, Math.Round(c.X), Math.Round(c.Y), Math.Round(c.Strength, 2), c.Ships))],
        [.. world.Holes.Select(h => new HoleState(Math.Round(h.X), Math.Round(h.Y), Math.Round(h.Age, 2)))],
        [.. world.Monsters.Select(m => new MonsterState(m.Id, m.Kind, Math.Round(m.X, 1), Math.Round(m.Y, 1), Math.Round(m.Angle, 3), Math.Round(m.Health), m.MaxHealth, Math.Round(m.Age, 2),
            [.. m.Parts.SelectMany(p => new[] { Math.Round(p.X), Math.Round(p.Y) })], Math.Round(m.WakesIn, 1),
            [.. m.Trail.SelectMany(e => new[] { Math.Round(e.X), Math.Round(e.Y), Math.Round(m.Age - e.LitAt, 2) })],
            [.. m.Strikes.Select(s => new StrikeState(Math.Round(s.Angle, 3), Math.Round(s.Length), Math.Round(s.Age, 2)))], m.Friend?.Side, Math.Round(m.CharmedFor, 1), m.FrozenFor > 0, m.Level, m.ResistedFor > 0, m.Parts[0].Radius, Math.Round(m.PullReach)))],
        world.Tutorial is { } step ? new(step, Rounded(world.TutorialTarget?.X), Rounded(world.TutorialTarget?.Y)) : null);

    private static double? Rounded(double? place) => place is { } p ? Math.Round(p, 1) : null;
}
