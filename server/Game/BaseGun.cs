namespace Asteroids.Server.Game;

/// <summary>One step of the gun that every base has. Better ones are bought in the shop.</summary>
/// <param name="Price">Coins to get here from the step before.</param>
/// <param name="ReloadSeconds">Shortest time between two shots.</param>
/// <param name="Range">How near an opponent may come before it fires, from the middle of the base.</param>
/// <param name="Shot">What it fires, or null for a laser.</param>
public sealed record GunClass(int Price, double ReloadSeconds, double Range, ShotKind? Shot = null, double BeamDamage = 0)
{
    private static readonly GunClass[] All =
    [
        new(Price: 0, ReloadSeconds: 1.0, Range: 600, ShotKind.Basic),
        new(Price: 100, ReloadSeconds: 0.5, Range: 600, ShotKind.Basic),
        new(Price: 200, ReloadSeconds: 0.8, Range: 680, ShotKind.Heavy),
        new(Price: 300, ReloadSeconds: 1.0, Range: 760, BeamDamage: 30),
    ];

    /// <param name="level">From 1, which is the gun that every base starts with.</param>
    public static GunClass Of(int level) => All[level - 1];
    public static int Best => All.Length;
}

/// <summary>How good the guns are on each difficulty, for both teams.</summary>
/// <param name="AimError">How far off it may aim, in radians.</param>
/// <param name="Lead">How much it aims ahead of a moving ship, from 0, at where the ship is now, to 1, at where it will be.</param>
/// <param name="Slowness">What the reload times are multiplied by.</param>
public sealed record GunSkill(double AimError, double Lead, double Slowness)
{
    private static readonly GunSkill[] All =
    [
        new(AimError: 0.2, Lead: 0, Slowness: 1.8),
        new(AimError: 0.13, Lead: 0.5, Slowness: 1.4),
        new(AimError: 0.08, Lead: 0.9, Slowness: 1.1),
    ];

    public static GunSkill Of(Difficulty difficulty) => All[(int)difficulty];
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
    public double? Step(double seconds, (double Dx, double Dy, double VelocityX, double VelocityY)? target, GunSkill skill, Random? random)
    {
        _reload = Math.Max(0, _reload - seconds);
        if (target is not var (dx, dy, velocityX, velocityY)) return null;

        // A laser is there at once, so it needs no lead.
        var flight = skill.Lead * (Class.Shot is { } shot ? (Math.Sqrt(dx * dx + dy * dy) - HomeBase.Size) / ShotClass.Of(shot).Speed : 0);
        var off = WrapMath.Delta(Angle, Math.Atan2(dy + velocityY * flight, dx + velocityX * flight), 2 * Math.PI);
        Angle = WrapMath.Delta(0, Angle + Math.Clamp(off, -TurnSpeed * seconds, TurnSpeed * seconds), 2 * Math.PI);
        if (_reload > 0 || Math.Abs(off) > 0.1) return null;

        _reload = Class.ReloadSeconds * skill.Slowness;
        return Angle + (random is null ? 0 : (random.NextDouble() * 2 - 1) * skill.AimError);
    }
}
