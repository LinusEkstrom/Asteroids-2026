using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

/// <summary>Runs the same examples as client/test/client.test.ts.</summary>
public class WrapMathTests
{
    private static readonly JsonElement Cases =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wrap.json"))).RootElement;

    private static double Get(JsonElement e, string name) => e.GetProperty(name).GetDouble();

    [Fact]
    public void Wrap_matches_the_shared_examples()
    {
        foreach (var c in Cases.GetProperty("wrap").EnumerateArray())
            Assert.Equal(Get(c, "expected"), WrapMath.Wrap(Get(c, "value"), Get(c, "size")), 9);
    }

    [Fact]
    public void Delta_matches_the_shared_examples()
    {
        foreach (var c in Cases.GetProperty("delta").EnumerateArray())
            Assert.Equal(Get(c, "expected"), WrapMath.Delta(Get(c, "a"), Get(c, "b"), Get(c, "size")), 9);
    }
}
