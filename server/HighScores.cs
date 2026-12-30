using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>What one player reached in one match. Name can be empty, and then the player goes by the color of the ship.
/// Difficulty tells which list it is in. Scores saved before there was a list for each have null for a game without computer ships.
/// Game isn't the code in links. It, Match and Ship tell a page which entries came from the match it just showed.</summary>
public sealed record HighScore(string Name, int Color, int Score, int Kills, WorldSize Size, Difficulty? Difficulty, DateTime When, string Game, int Match, int Ship)
{
    /// <summary>Without computer ships there is less to fight, so those games share the list for easy.</summary>
    public Difficulty ListedAs() => Difficulty ?? Server.Game.Difficulty.Easy;
}

/// <summary>The best scores on this computer, a list for each difficulty. They are kept in a file, so they are still there after a restart.</summary>
/// <param name="file">Null keeps them in memory only.</param>
public sealed class HighScores(string? file, ILogger<HighScores>? logger = null)
{
    /// <summary>In each list.</summary>
    public const int Most = 10;

    private readonly Lock _lock = new();
    private List<HighScore>? _best;

    /// <summary>In the user's own folder rather than the game's, so that updating the game doesn't touch it.</summary>
    public static string DefaultFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "Asteroids", "highscores.json");

    /// <summary>Those of all lists together, the best first.</summary>
    public IReadOnlyList<HighScore> List()
    {
        lock (_lock) return [.. _best ??= Load()];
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
            Save(_best);
        }
    }

    /// <summary>Takes away one score, or returns false when it isn't in the list.</summary>
    public bool Remove(HighScore score)
    {
        lock (_lock)
        {
            _best ??= Load();
            if (!_best.Remove(score)) return false;
            Save(_best);
            return true;
        }
    }

    private List<HighScore> Load()
    {
        if (file is null || !File.Exists(file)) return [];
        try
        {
            var saved = JsonSerializer.Deserialize<List<HighScore?>>(File.ReadAllBytes(file), Json.Options) ?? [];
            return [.. saved.OfType<HighScore>().Where(s => s.Name is not null).GroupBy(s => s.ListedAs()).SelectMany(l => l.OrderByDescending(s => s.Score).Take(Most)).OrderByDescending(s => s.Score)];
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            logger?.LogWarning("Can't read the high scores in {File}: {Problem}", file, e.Message);
            // Keep what is there, because the next good score would overwrite it.
            try { File.Copy(file, file + ".broken", overwrite: true); }
            catch (Exception copy) when (copy is IOException or UnauthorizedAccessException) { }
            return [];
        }
    }

    private void Save(List<HighScore> scores)
    {
        if (file is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            // Written beside it and then moved, so that a crash halfway never leaves half a file.
            File.WriteAllBytes(file + ".new", Json.Write(scores));
            File.Move(file + ".new", file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger?.LogWarning("Can't save the high scores in {File}: {Problem}", file, e.Message);
        }
    }
}
