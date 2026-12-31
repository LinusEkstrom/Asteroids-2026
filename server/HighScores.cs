using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>What one player reached in one match. Name can be empty, and then the player goes by the color of the ship.
/// Difficulty tells which list it is in. Scores saved before there was a list for each have null for a game without computer ships.
/// Game isn't the code in links. It, Match and Ship tell a page which entries came from the match it just showed.
/// Provider is where the player had logged in, or null for somebody who only typed a name. Account is theirs, and only for the server.
/// Hero is null in scores saved before it was kept.</summary>
public sealed record HighScore(string Name, int Color, int Score, int Kills, WorldSize Size, Difficulty? Difficulty, DateTime When, string Game, int Match, int Ship,
    string? Provider = null, string? Account = null, Hero? Hero = null)
{
    /// <summary>Without computer ships there is less to fight, so those games share the list for the easiest level.</summary>
    public Difficulty ListedAs() => Difficulty ?? Server.Game.Difficulty.Easy;
}

/// <summary>The best scores on this computer, a list for each difficulty. They are kept in a file, so they are still there after a restart.</summary>
/// <param name="file">Null keeps them in memory only.</param>
public sealed class HighScores(string? file, ILogger<HighScores>? logger = null)
{
    /// <summary>In each list.</summary>
    public const int Most = 10;

    private readonly Lock _lock = new();
    private readonly SavedFile<List<HighScore?>> _saved = new(file, "high scores", logger);
    private List<HighScore>? _best;

    /// <summary>In the user's own folder rather than the game's, so that updating the game doesn't touch it.</summary>
    public static string DefaultFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "Asteroids", "highscores.json");

    /// <summary>Those of all lists together, the best first, and without the accounts, because everyone can see them.</summary>
    public IReadOnlyList<HighScore> List()
    {
        lock (_lock) return [.. (_best ??= Load()).Select(s => s with { Account = null })];
    }

    /// <summary>Adds a score if it is good enough for the list of its difficulty.</summary>
    public void Add(HighScore score)
    {
        if (score.Score <= 0) return;
        lock (_lock)
        {
            _best ??= Load();
            // Whoever reached a score first stays ahead of those who equal it.
            var place = _best.FindIndex(s => s.Score < score.Score);
            if (place < 0) place = _best.Count;
            if (_best.Take(place).Count(s => s.ListedAs() == score.ListedAs()) >= Most) return;
            _best.Insert(place, score);
            if (_best.Count(s => s.ListedAs() == score.ListedAs()) > Most) _best.RemoveAt(_best.FindLastIndex(s => s.ListedAs() == score.ListedAs()));
            _saved.Write([.. _best]);
        }
    }

    /// <summary>Keeps the scores of a deleted account, but nothing about the login.</summary>
    public void Forget(string account)
    {
        lock (_lock)
        {
            _best ??= Load();
            if (!_best.Exists(s => s.Account == account)) return;
            _best = [.. _best.Select(s => s.Account == account ? s with { Provider = null, Account = null } : s)];
            _saved.Write([.. _best]);
        }
    }

    /// <summary>Takes away one score as it is in the list, or returns false when it isn't in the list.</summary>
    public bool Remove(HighScore score)
    {
        lock (_lock)
        {
            _best ??= Load();
            var place = _best.FindIndex(s => s with { Account = null } == score);
            if (place < 0) return false;
            _best.RemoveAt(place);
            _saved.Write([.. _best]);
            return true;
        }
    }

    private List<HighScore> Load() =>
        [.. (_saved.Read() ?? []).OfType<HighScore>().Where(s => s.Name is not null).GroupBy(s => s.ListedAs()).SelectMany(l => l.OrderByDescending(s => s.Score).Take(Most)).OrderByDescending(s => s.Score)];
}
