namespace Asteroids.Server.Game;

/// <summary>Anything that a shot can hit.</summary>
public interface ITarget
{
    double X { get; }
    double Y { get; }
    double Radius { get; }
    /// <summary>False while it is destroyed or protected. Everything passes straight through it then.</summary>
    bool Solid { get; }
    void TakeDamage(double amount);
}
