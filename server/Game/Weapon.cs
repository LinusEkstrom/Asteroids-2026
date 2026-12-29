namespace Asteroids.Server.Game;

/// <summary>The order is that of the keys 1 to 5.</summary>
public enum Weapon { Basic, Heavy, ShortLaser, LongLaser, ClusterBomb }

/// <param name="ReloadSeconds">Shortest time between two shots.</param>
/// <param name="Ammunition">How much one power-up holds. The basic gun never runs out.</param>
/// <param name="Shot">What it fires, or null for a laser.</param>
/// <param name="BeamLength">Reach of a laser in world units.</param>
/// <param name="BeamDamage">What a laser takes from everything in its way.</param>
public sealed record WeaponClass(double ReloadSeconds, int Ammunition, ShotKind? Shot = null, double BeamLength = 0, double BeamDamage = 0)
{
    private static readonly WeaponClass[] All =
    [
        new(ReloadSeconds: 0.2, Ammunition: 0, ShotKind.Basic),
        new(ReloadSeconds: 0.25, Ammunition: 40, ShotKind.Heavy),
        new(ReloadSeconds: 0.4, Ammunition: 15, BeamLength: 300, BeamDamage: 20),
        new(ReloadSeconds: 0.5, Ammunition: 10, BeamLength: 700, BeamDamage: 40),
        new(ReloadSeconds: 0.8, Ammunition: 3, ShotKind.Bomb),
    ];

    public static WeaponClass Of(Weapon weapon) => All[(int)weapon];
    public static int Count => All.Length;
}
