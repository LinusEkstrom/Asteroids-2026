namespace Asteroids.Server.Game;

/// <summary>
/// Maths for a world whose opposite edges are joined.
/// client/src/wrap.ts holds the same two functions; testcases/wrap.json checks both.
/// </summary>
public static class WrapMath
{
    /// <summary>Moves a coordinate back into the range [0, size).</summary>
    public static double Wrap(double value, double size)
    {
        var wrapped = value % size;
        if (wrapped < 0) wrapped += size;
        // A tiny negative value plus size can round up to size itself.
        return wrapped >= size ? 0 : wrapped;
    }

    /// <summary>Shortest signed distance from a to b, going across an edge if that is closer.</summary>
    public static double Delta(double a, double b, double size)
    {
        var d = b - a;
        // Floor(x + 0.5) rounds the way JavaScript does. Math.Round treats halves differently.
        return d - size * Math.Floor(d / size + 0.5);
    }
}
