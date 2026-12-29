namespace Asteroids.Server.Game;

/// <summary>Who flies a ship. client/src/heroes.ts has their names, faces and words.</summary>
public enum Hero { Vega, Bulk, Magda, Flint }

/// <summary>What sets the heroes apart. Any hero can fly any ship.</summary>
/// <param name="SkillPause">Seconds until the skill on R is ready again.</param>
/// <param name="BigPause">The same for the big skill on F.</param>
public sealed record HeroClass(double SkillPause, double BigPause)
{
    private static readonly HeroClass[] All = [new(8, 45), new(20, 60), new(12, 50), new(10, 50)];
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

    // Vega's ghost lap: nothing can hit her, and she can't fire.
    public const double GhostSeconds = 2;

    // Bulk's umbrella follows him, and stops shots and rocks for everyone inside.
    public const double UmbrellaSeconds = 4;
    public const double UmbrellaRadius = 170;

    // Magda's black hole opens in front of her.
    public const double HoleSeconds = 3;
    public const double HoleRange = 480;
    public const double HoleAhead = 330;

    // Flint's shower falls in a fan in front of him.
    public const int ShowerRocks = 8;
    public const double ShowerSpread = 0.5; // radians to each side
    public const double ShowerDamage = 25;
}

/// <summary>What experience gives, from level 1 to 6. It starts over with each match.</summary>
public static class HeroLevels
{
    /// <summary>Experience needed for each level.</summary>
    public static readonly IReadOnlyList<int> Needs = [0, 100, 400, 800, 1400, 2200];
    public static int Of(int experience) => Needs.Count(need => experience >= need);

    /// <summary>The level that brings the big skill.</summary>
    public const int BigSkill = 3;
    /// <summary>The level that makes both skills ready sooner.</summary>
    public const int Quick = 5;
    public const double QuickPause = 0.8;
    /// <summary>What levels 2, 4 and 6 add to health and damage, as a share.</summary>
    public const double Boost = 0.05;

    public const int ForShip = 100;
    /// <summary>For rocks, from huge to tiny.</summary>
    public static readonly IReadOnlyList<int> ForRock = [10, 5, 2, 1];
    /// <summary>Teammates this near get half as much each.</summary>
    public const double ShareRange = 900;
}

/// <summary>Stops shots from the other team, wherever Bulk is.</summary>
public sealed class Umbrella(Ship owner) : ITarget
{
    public Ship Owner { get; } = owner;
    public double X => Owner.X;
    public double Y => Owner.Y;
    public double Radius => HeroClass.UmbrellaRadius;
    public bool Solid => Owner is { Alive: true, UmbrellaFor: > 0 };
    public void TakeDamage(double amount, Ship? by = null) { }
}

/// <summary>Pulls in rocks, and ships of the other team.</summary>
public sealed class BlackHole(int side, double x, double y)
{
    public int Side { get; } = side;
    public double X { get; } = x;
    public double Y { get; } = y;
    public double Age { get; set; }
}
