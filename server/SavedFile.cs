using System.Text.Json;

namespace Asteroids.Server;

/// <summary>Keeps something in a JSON file, so that it is still there after a restart. Problems are logged, and never stop the game.</summary>
/// <param name="file">Null keeps nothing.</param>
/// <param name="what">What it holds, for the log.</param>
public sealed class SavedFile<T>(string? file, string what, ILogger? logger = null) where T : class
{
    /// <summary>Null when there is nothing, or when it can't be read.</summary>
    public T? Read()
    {
        if (file is null || !File.Exists(file)) return null;
        try { return JsonSerializer.Deserialize<T>(File.ReadAllBytes(file), Json.Options); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            logger?.LogWarning("Can't read the {What} in {File}: {Problem}", what, file, e.Message);
            // Keep what is there, because the next save would overwrite it.
            try { File.Copy(file, file + ".broken", overwrite: true); }
            catch (Exception copy) when (copy is IOException or UnauthorizedAccessException) { }
            return null;
        }
    }

    public void Write(T content)
    {
        if (file is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            // Written beside it and then moved, so that a crash halfway never leaves half a file.
            File.WriteAllBytes(file + ".new", Json.Write(content));
            File.Move(file + ".new", file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger?.LogWarning("Can't save the {What} in {File}: {Problem}", what, file, e.Message);
        }
    }
}
