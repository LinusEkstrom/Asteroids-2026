using System.Diagnostics;
using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>One line in the list of games on the start screen. Host is the nickname of its first player, which can be empty.
/// Level goes from 1, easy, to 5, hard, and Computers is whether computer ships take the empty places. StartsIn is in seconds, or null when the game has started.</summary>
public sealed record GameSummary(string Code, string Host, WorldSize Size, int Level, bool Computers, int Players, int MaxPlayers, int? StartsIn);

/// <summary>A ship in the list of those who are in a game already.</summary>
public sealed record ShipSummary(int Id, string Name, int Color, int Side, Hero Hero, bool Computer);

/// <summary>What someone sees before choosing a hero and a team in a game.</summary>
public sealed record GameDetails(GameSummary About, IReadOnlyList<ShipSummary> Ships, HelpLevel MostHelp);

/// <param name="Address">Where others on the network reach the server, or null when only this computer can.</param>
public sealed record ServerAddress(string? Address);

/// <summary>All games on this server.</summary>
public sealed class Lobby(MatchRules rules, ServerAddress server, HighScores scores, VisitorLimits? limits = null, Accounts? accounts = null, HeroStatistics? heroes = null)
{
    public const int MaxGames = 10;
    /// <summary>Tutorials are small and for one player, so they don't take the place of games.</summary>
    public const int MaxTutorials = 40;
    public const int MaxNameLength = 16;
    /// <summary>An empty game stays for a while, so that its only player can reload the page.</summary>
    public const double KeepEmptySeconds = 60;
    /// <summary>The code is the only key to a game that isn't listed, so it must be hard to guess.</summary>
    public const int CodeLength = 7;
    private const string Letters = "BCDFGHJKLMNPQRSTVWXZ"; // Without vowels, so that they don't make words.

    private readonly Lock _lock = new();
    private readonly List<RunningGame> _games = [];

    private readonly VisitorLimits _limits = limits ?? new();

    /// <summary>Starts a game with its first player, or returns null when there are too many games, or too many by this visitor.</summary>
    public (RunningGame Game, Player Player)? Create(GameOptions options, string name, Visitor? by = null, string? tab = null)
    {
        by ??= Visitor.Here;
        lock (_lock)
        {
            if (!by.AtHome && _games.Count(g => !g.IsTutorial && g.Maker == by && g.EmptyFor == 0) >= VisitorLimits.GamesAtOnce || !_limits.TryMakeGame(by)) return null;
            // Games that nobody is in make room for new ones.
            return MakeRoom(tutorial: false, MaxGames) ? Add(options, name, by, tab) : null;
        }
    }

    /// <summary>Starts a tutorial for one new player, or returns null when there are too many.</summary>
    public (RunningGame Game, Player Player)? CreateTutorial(string name, Visitor? by = null, string? tab = null)
    {
        by ??= Visitor.Here;
        lock (_lock)
        {
            if (!_limits.TryMakeTutorial(by) || !MakeRoom(tutorial: true, MaxTutorials)) return null;
            return Add(new GameOptions(WorldSize.Small, 1, Difficulty.Easy, Computers: false, Tutorial: true), name, by, tab);
        }
    }

    /// <summary>Joins the game on level 1 with computer ships and the most players that anyone may join, also when it has started, or makes one. For those who come from the tutorial, so that they end up together.</summary>
    public (RunningGame Game, Player Player)? PlayTogether(string name, Visitor? by = null, string? tab = null)
    {
        by ??= Visitor.Here;
        lock (_lock)
        {
            var open = _games.Where(g => g.IsListed && !g.HasRemoved(by)).Select(g => (Game: g, About: g.Summarize()))
                .Where(g => g.About is { Players: > 0, Computers: true, Level: 1 }).OrderByDescending(g => g.About.Players);
            foreach (var (game, _) in open)
                if (game.Join(null, name, by, tab: tab) is { } player) return (game, player);
            return Create(new GameOptions(WorldSize.Small, World.MaxShips / 2, Difficulty.Easy, Listed: true), name, by, tab);
        }
    }

    /// <summary>Forgets an empty game if there are too many. Returns false when that isn't enough.</summary>
    private bool MakeRoom(bool tutorial, int most)
    {
        bool IsFull() => _games.Count(g => g.IsTutorial == tutorial) >= most;
        if (IsFull() && _games.Find(g => g.IsTutorial == tutorial && g.EmptyFor > 0) is { } empty) _games.Remove(empty);
        return !IsFull();
    }

    private (RunningGame Game, Player Player) Add(GameOptions options, string name, Visitor by, string? tab)
    {
        string code;
        do code = new string(System.Security.Cryptography.RandomNumberGenerator.GetItems<char>(Letters, CodeLength));
        while (_games.Exists(g => g.Code == code));

        var game = new RunningGame(code, options, rules, server.Address, scores, by, accounts, heroes);
        _games.Add(game);
        return (game, game.Join(0, name, by, game.HostKey, tab)!);
    }

    /// <summary>Joins the game that waits with the most players, or makes a new one when none waits. Whoever does this wants others to come, so the new one is listed.</summary>
    public (RunningGame Game, Player Player)? FindOrCreate(GameOptions options, string name, Visitor? by = null, string? tab = null)
    {
        by ??= Visitor.Here;
        lock (_lock)
        {
            var waiting = _games.Where(g => IsShownTo(g, by) && !g.HasRemoved(by)).Select(g => (Game: g, About: g.Summarize())).Where(g => g.About is { StartsIn: not null, Players: > 0 }).OrderByDescending(g => g.About.Players);
            foreach (var (game, _) in waiting)
                if (game.Join(null, name, by, tab: tab) is { } player) return (game, player);
            return Create(options with { Listed = true }, name, by, tab);
        }
    }

    public RunningGame? Find(string code)
    {
        lock (_lock) return _games.Find(g => g.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>At home every game is listed, and over the internet only those that anyone may join.</summary>
    private static bool IsShownTo(RunningGame game, Visitor visitor) => !game.IsTutorial && (game.IsListed || visitor.AtHome);

    /// <summary>The games that someone plays and that this visitor may see, the oldest first.</summary>
    public IReadOnlyList<GameSummary> List(Visitor? visitor = null)
    {
        lock (_lock) return [.. _games.Where(g => IsShownTo(g, visitor ?? Visitor.Here)).Select(g => g.Summarize()).Where(g => g.Players > 0)];
    }

    /// <summary>Moves all games one tick on, and forgets those that have been empty for long.</summary>
    public void Advance()
    {
        RunningGame[] games;
        lock (_lock)
        {
            _games.RemoveAll(g => g.EmptyFor > KeepEmptySeconds);
            games = [.. _games];
        }
        foreach (var game in games) game.Advance();
    }

    /// <summary>A nickname that is safe to show to others: one short line without invisible characters. It can be empty.</summary>
    public static string CleanName(string? name)
    {
        var runes = (name ?? "").EnumerateRunes()
            .Select(r => System.Text.Rune.IsWhiteSpace(r) ? new System.Text.Rune(' ') : r)
            .Where(r => System.Text.Rune.GetUnicodeCategory(r) is not (System.Globalization.UnicodeCategory.Control
                or System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.PrivateUse
                or System.Globalization.UnicodeCategory.OtherNotAssigned));
        var words = string.Concat(runes).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(string.Join(' ', words).EnumerateRunes().Take(MaxNameLength)).Trim();
    }
}

/// <summary>Keeps all games going at the same pace.</summary>
public sealed class GameLoop(Lobby lobby) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        // Timers are imprecise, especially on Windows, so the clock decides how many ticks are due.
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(5));
        var clock = Stopwatch.StartNew();
        long done = 0;

        while (await timer.WaitForNextTickAsync(stopping))
        {
            var due = (long)(clock.Elapsed.TotalSeconds * RunningGame.TickRate);
            // After a long pause, such as the laptop sleeping, carry on instead of catching up.
            if (due - done > RunningGame.TickRate / 4) done = due - 1;
            for (; done < due; done++) lobby.Advance();
        }
    }
}
