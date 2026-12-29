namespace Asteroids.Server.Game;

/// <summary>One step of the gun that every base has. Better ones are bought in the shop.</summary>
/// <param name="Price">Coins to get here from the step before.</param>
/// <param name="ReloadSeconds">Shortest time between two shots.</param>
/// <param name="Range">How near an opponent may come before it fires, from the middle of the base.</param>
/// <param name="Damage">What each hit takes.</param>
/// <param name="Shot">What it fires, or null for a laser.</param>
public sealed record GunClass(int Price, double ReloadSeconds, double Range, double Damage, ShotKind? Shot = null)
{
    private static readonly GunClass[] All =
    [
        new(Price: 0, ReloadSeconds: 1.0, Range: 600, Damage: 10, ShotKind.Basic),
        new(Price: 100, ReloadSeconds: 0.5, Range: 600, Damage: 15, ShotKind.Basic),
        new(Price: 200, ReloadSeconds: 0.8, Range: 680, Damage: 30, ShotKind.Heavy),
        new(Price: 300, ReloadSeconds: 1.0, Range: 760, Damage: 40),
    ];

    /// <param name="level">From 1, which is the gun that every base starts with.</param>
    public static GunClass Of(int level) => All[level - 1];
    public static int Best => All.Length;
}

/// <summary>How good a gun is depends both on the gun and on the difficulty, which is the same for both teams.</summary>
public static class GunSkill
{
    /// <summary>How often it aims right, for each difficulty and then each gun. A ship that turns in time gets away even then.</summary>
    private static readonly double[][] Accuracy =
    [
        // At a ship that flies. Basic, fast, heavy and laser.
        [0.15, 0.25, 0.35, 0.50], // Easy
        [0.30, 0.42, 0.55, 0.70], // Moderate
        [0.50, 0.62, 0.75, 0.90], // Hard
    ];

    /// <summary>How often any gun aims right at a ship that stands still, for each difficulty.</summary>
    private static readonly double[] StillAccuracy = [0.70, 0.85, 0.95];
    /// <summary>From this speed on, in units per second, only the table counts. Below it, slower ships are hit more often.</summary>
    public const double SafeSpeed = 120;

    /// <summary>What the reload times are multiplied by on each difficulty.</summary>
    private static readonly double[] Slowness = [1.8, 1.4, 1.1];

    /// <param name="speed">Of the target.</param>
    public static double AccuracyOf(Difficulty difficulty, int level, double speed = SafeSpeed)
    {
        var moving = Accuracy[(int)difficulty][level - 1];
        var slowness = Math.Clamp(1 - speed / SafeSpeed, 0, 1);
        return moving + Math.Max(0, StillAccuracy[(int)difficulty] - moving) * slowness;
    }
    public static double SlownessOf(Difficulty difficulty) => Slowness[(int)difficulty];
}

public sealed class BaseGun
{
    /// <summary>Whoever just damaged the base is fired at from this far, which is as far as ordinary shots reach. So nobody can attack without being shot at.</summary>
    public const double AnswerRange = 900;
    public const double AnswerSeconds = 3;
    private const double TurnSpeed = 5; // radians per second

    private double _reload;

    public int Level { get; private set; } = 1;
    public GunClass Class => GunClass.Of(Level);
    /// <summary>What the next step costs, or null when it is the best already.</summary>
    public int? NextPrice => Level < GunClass.Best ? GunClass.Of(Level + 1).Price : null;
    public double Angle { get; private set; } = -Math.PI / 2;

    public void Upgrade() => Level = Math.Min(GunClass.Best, Level + 1);
    public void Reset() => (Level, _reload) = (1, 0);

    /// <summary>Turns towards something that is (dx, dy) from the gun and moves. Returns the direction to fire in, or null when it can't fire yet.</summary>
    public double? Step(double seconds, (double Dx, double Dy, double VelocityX, double VelocityY)? target, Difficulty difficulty, Random? random)
    {
        _reload = Math.Max(0, _reload - seconds);
        if (target is not var (dx, dy, velocityX, velocityY)) return null;

        // Aim where the target will be. A laser is there at once.
        var flight = Class.Shot is { } shot ? (Math.Sqrt(dx * dx + dy * dy) - HomeBase.Size) / ShotClass.Of(shot).Speed : 0;
        var off = WrapMath.Delta(Angle, Math.Atan2(dy + velocityY * flight, dx + velocityX * flight), 2 * Math.PI);
        Angle = WrapMath.Delta(0, Angle + Math.Clamp(off, -TurnSpeed * seconds, TurnSpeed * seconds), 2 * Math.PI);
        if (_reload > 0 || Math.Abs(off) > 0.1) return null;

        _reload = Class.ReloadSeconds * GunSkill.SlownessOf(difficulty);
        if (random is null || random.NextDouble() < GunSkill.AccuracyOf(difficulty, Level, Math.Sqrt(velocityX * velocityX + velocityY * velocityY))) return Angle;
        // A miss passes near the target, on either side.
        var miss = (80 + random.NextDouble() * 80) / Math.Max(HomeBase.Size, Math.Sqrt(dx * dx + dy * dy));
        return random.Next(2) == 0 ? Angle + miss : Angle - miss;
    }
}
