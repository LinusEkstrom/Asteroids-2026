namespace Asteroids.Server.Game;

/// <summary>Who flies a ship. client/src/heroes.ts has their names, faces and words.</summary>
public enum Hero { Vega, Bulk, Magda, Flint }

/// <summary>What sets the heroes apart. Any hero can fly any ship.</summary>
/// <param name="SkillPause">Seconds until the skill on R is ready again.</param>
public sealed record HeroClass(double SkillPause)
{
    private static readonly HeroClass[] All = [new(8), new(20), new(12), new(10)];
    public static HeroClass Of(Hero hero) => All[(int)hero];
    public static int Count => All.Length;

    // Vega dashes the way her ship points.
    public const double DashSeconds = 1.0;
    public const double DashSpeed = 950;

    // Bulk gives shield to himself and to teammates this near.
    public const double PackRange = 450;
    public const double PackShield = 25;

    // Magda pulls in coins and pickups from this far away.
    public const double PullRange = 650;
    public const double PullSpeed = 950;
    public const double PullSeconds = 1.5;

    // Flint throws the nearest rock, if there is one this near.
    public const double GrabRange = 350;
    public const double ThrowSpeed = 700;
    public const double ThrowSeconds = 1.6;
    public const double ThrowDamage = 60;
}
