using System.Diagnostics;
using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>One line in the list of games on the start screen. Host is the nickname of its first player, which can be empty.
/// Computers is null without computer ships, and StartsIn is in seconds, or null when the game has started.</summary>
public sealed record GameSummary(string Code, string Host, WorldSize Size, Difficulty? Computers, int Players, int MaxPlayers, int? StartsIn);

/// <param name="Address">Where others on the network reach the server, or null when only this computer can.</param>
public sealed record ServerAddress(string? Address);

/// <summary>All games on this server.</summary>
public sealed class Lobby(MatchRules rules, ServerAddress server, HighScores scores)
{
    public const int MaxGames = 10;
    public const int MaxNameLength = 16;
    /// <summary>An empty game stays for a while, so that its only player can reload the page.</summary>
    public const double KeepEmptySeconds = 60;
    private const string Letters = "BCDFGHJKLMNPQRSTVWXZ"; // Without vowels, so that they don't make words.

    private readonly Lock _lock = new();
    private readonly List<RunningGame> _games = [];

    /// <summary>Starts a game with its first player, or returns null when there are too many games.</summary>
    public (RunningGame Game, Player Player)? Create(GameOptions options, string name)
    {
        lock (_lock)
        {
            // Games that nobody is in make room for new ones.
            if (_games.Count >= MaxGames && _games.Find(g => g.EmptyFor > 0) is { } empty) _games.Remove(empty);
            if (_games.Count >= MaxGames) return null;
            string code;
            do code = new string(Random.Shared.GetItems<char>(Letters, 4));
            while (_games.Exists(g => g.Code == code));

            var game = new RunningGame(code, options, rules, server.Address, scores);
            _games.Add(game);
            return (game, game.Join(0, name)!);
        }
    }

    /// <summary>Joins the game that waits with the most players, or makes a new one when none waits.</summary>
    public (RunningGame Game, Player Player)? FindOrCreate(GameOptions options, string name)
    {
        lock (_lock)
        {
            var waiting = _games.Select(g => (Game: g, About: g.Summarize())).Where(g => g.About is { StartsIn: not null, Players: > 0 }).OrderByDescending(g => g.About.Players);
            foreach (var (game, _) in waiting)
                if (game.Join(null, name) is { } player) return (game, player);
            return Create(options, name);
        }
    }

    public RunningGame? Find(string code)
    {
        lock (_lock) return _games.Find(g => g.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The games that someone plays, the oldest first.</summary>
    public IReadOnlyList<GameSummary> List()
    {
        lock (_lock) return [.. _games.Select(g => g.Summarize()).Where(g => g.Players > 0)];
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
