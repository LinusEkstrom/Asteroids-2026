namespace Asteroids.Server.Game;

/// <summary>Who flies a ship. client/src/heroes.ts has their names, faces and words.</summary>
public enum Hero { Vega, Bulk, Magda, Flint, Wilma }

/// <summary>What sets the heroes apart. Any hero can fly any ship.</summary>
/// <param name="SkillPause">Seconds until the skill on R is ready again.</param>
/// <param name="BigPause">The same for the big skill on F.</param>
public sealed record HeroClass(double SkillPause, double BigPause)
{
    private static readonly HeroClass[] All =
    [
        new(8, 45) { Acceleration = 1.15, TopSpeed = 1.1, Health = 0.85 },
        new(20, 60) { Acceleration = 0.85, HomeRocks = 1.5, HomeOpponents = 1.15 },
        new(12, 50) { Coins = 1.2, Opponents = 0.9 },
        new(10, 50) { Rocks = 1.25, Opponents = 0.85 },
        new(12, 60) { Monsters = 1.25, Opponents = 0.85 },
    ];

    // The role: what a hero does better and worse than others. 1 is like everyone else.
    public double Acceleration { get; init; } = 1;
    public double TopSpeed { get; init; } = 1;
    public double Health { get; init; } = 1;
    /// <summary>What coins are worth to this hero.</summary>
    public double Coins { get; init; } = 1;
    /// <summary>Damage of shots and beams. Skills do the same damage for everyone.</summary>
    public double Rocks { get; init; } = 1;
    /// <summary>To ships of the other team and their base.</summary>
    public double Opponents { get; init; } = 1;
    public double Monsters { get; init; } = 1;
    /// <summary>The same for rocks and opponents, on top of that, while this hero is as near to the own base as its gun reaches.</summary>
    public double HomeRocks { get; init; } = 1;
    public double HomeOpponents { get; init; } = 1;

    public static HeroClass Of(Hero hero) => All[(int)hero];
    public static int Count => All.Length;

    // Vega dashes the way her ship points.
    public const double DashSeconds = 1.0;
    public const double DashSpeed = 950;

    // Bulk gives shield to himself and to teammates this near.
    public const double PackRange = 450;
    public const double PackShield = 25;

    // Magda pulls in coins and pickups in front of her, from this far away and this many radians to each side.
    public const double PullRange = 800;
    public const double PullSpread = 50 * Math.PI / 180;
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

    // Wilma's whistle freezes monsters, and makes opponents fly at half speed. Taming says for how long monsters stand still.
    public const double WhistleRange = 350;
    public const double SlowSeconds = 2;
    public const double WhistleSpeed = 0.5;

    // Her new best friend is the nearest monster, or some small moths when there is none.
    public const double CharmRange = 500;
    public const int CalledMoths = 3;
    /// <summary>How long a monster leaves her alone afterwards.</summary>
    public const double GoodbyeSeconds = 5;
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

/// <summary>How long Wilma's skills work on a monster, in seconds. It depends on her level and the monster's, and 0 means that it is too strong for her.</summary>
public static class Taming
{
    // A row for each monster level from 1 to 5, and a column for each hero level from 1 to 6.
    private static readonly double[][] Freezing =
    [
        [3, 3.5, 4, 4.5, 5, 5.5],
        [2, 2.5, 3, 3.5, 4, 4.5],
        [1, 1.5, 2, 2.5, 3, 3.5],
        [0.3, 0.5, 1, 1.5, 2, 2.5],
        [0, 0, 0.3, 0.5, 1, 1.5],
    ];
    private static readonly double[][] Charming =
    [
        [0, 0, 30, 35, 40, 45],
        [0, 0, 25, 30, 35, 40],
        [0, 0, 20, 25, 30, 35],
        [0, 0, 8, 12, 16, 20],
        [0, 0, 0, 0, 0, 0],
    ];

    public static double FreezeSeconds(int heroLevel, int monsterLevel) => Freezing[monsterLevel - 1][heroLevel - 1];
    public static double CharmSeconds(int heroLevel, int monsterLevel) => Charming[monsterLevel - 1][heroLevel - 1];
}

/// <summary>Stops shots from the other team, wherever Bulk is.</summary>
public sealed class Umbrella(Ship owner) : ITarget
{
    public Ship Owner { get; } = owner;
    public double X => Owner.X;
    public double Y => Owner.Y;
    public double Radius => HeroClass.UmbrellaRadius;
    public bool Solid => Owner is { Alive: true, UmbrellaFor: > 0 };
    public int? Team => Owner.Side;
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
