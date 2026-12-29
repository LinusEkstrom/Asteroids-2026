namespace Asteroids.Server.Game;

/// <summary>Players only see the names.</summary>
public enum WorldSize { Small, Medium, Large }

public static class WorldSizes
{
    /// <summary>In world units. A screen shows about 1600 by 900.</summary>
    public static (double Width, double Height) Of(WorldSize size) => size switch
    {
        WorldSize.Small => (3200, 1800),
        WorldSize.Medium => (4800, 2700),
        _ => (6400, 3600),
    };
}
