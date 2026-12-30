using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>What one player reached in one match. Name can be empty, and then the player goes by the color of the ship.
/// Difficulty is null without computer ships.
/// Game isn't the code in links. It, Match and Ship tell a page which entries came from the match it just showed.</summary>
public sealed record HighScore(string Name, int Color, int Score, int Kills, WorldSize Size, Difficulty? Difficulty, DateTime When, string Game, int Match, int Ship);

/// <summary>The best scores on this computer. They are kept in a file, so they are still there after a restart.</summary>
/// <param name="file">Null keeps them in memory only.</param>
public sealed class HighScores(string? file, ILogger<HighScores>? logger = null)
{
    public const int Most = 10;

    private readonly Lock _lock = new();
    private readonly SavedFile<List<HighScore?>> _saved = new(file, "high scores", logger);
    private List<HighScore>? _best;

    /// <summary>In the user's own folder rather than the game's, so that updating the game doesn't touch it.</summary>
    public static string DefaultFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "Asteroids", "highscores.json");

    /// <summary>The best first.</summary>
    public IReadOnlyList<HighScore> List()
    {
        lock (_lock) return [.. _best ??= Load()];
    }

    /// <summary>Adds a score if it is good enough.</summary>
    public void Add(HighScore score)
    {
        if (score.Score <= 0) return;
        lock (_lock)
        {
            _best ??= Load();
            // Whoever reached a score first stays ahead of those who equal it.
            var place = _best.FindIndex(s => s.Score < score.Score);
            if (place < 0) place = _best.Count;
            if (place >= Most) return;
            _best.Insert(place, score);
            if (_best.Count > Most) _best.RemoveAt(Most);
            _saved.Write([.. _best]);
        }
    }

    /// <summary>Takes away one score, or returns false when it isn't in the list.</summary>
    public bool Remove(HighScore score)
    {
        lock (_lock)
        {
            _best ??= Load();
            if (!_best.Remove(score)) return false;
            _saved.Write([.. _best]);
            return true;
        }
    }

    private List<HighScore> Load() => [.. (_saved.Read() ?? []).OfType<HighScore>().Where(s => s.Name is not null).OrderByDescending(s => s.Score).Take(Most)];
}
