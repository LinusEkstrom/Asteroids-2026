using System.Text.Json;
using System.Text.Json.Serialization;

namespace Asteroids.Server.Game;

/// <summary>How hard a game is, from the easiest to the hardest. Players see them as level 1 to 5.</summary>
[JsonConverter(typeof(DifficultyNumbers))]
public enum Difficulty { Easy, Mild, Moderate, Tough, Hard }

public static class Levels
{
    /// <summary>The numbers in saved scores and statistics. There were only easy, moderate and hard at first, so the two between them got the next free numbers.</summary>
    private static readonly int[] Saved = [0, 3, 1, 4, 2];

    /// <summary>From 1, easy, to 5, hard.</summary>
    public static int Level(this Difficulty difficulty) => (int)difficulty + 1;
    /// <summary>The nearest one, when there is no such level.</summary>
    public static Difficulty Of(int level) => (Difficulty)Math.Clamp(level - 1, 0, Saved.Length - 1);

    public static int SavedNumber(this Difficulty difficulty) => Saved[(int)difficulty];
    public static Difficulty FromSaved(int number) => (Difficulty)Math.Max(0, Array.IndexOf(Saved, number));
}

/// <summary>Writes difficulties as their saved numbers, so that files from before there were five levels still mean the same.</summary>
public sealed class DifficultyNumbers : JsonConverter<Difficulty>
{
    public override Difficulty Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number) ? Levels.FromSaved(number) : throw new JsonException();
    public override void Write(Utf8JsonWriter writer, Difficulty value, JsonSerializerOptions options) => writer.WriteNumberValue(value.SavedNumber());
}
