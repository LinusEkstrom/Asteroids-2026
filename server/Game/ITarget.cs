namespace Asteroids.Server.Game;

/// <summary>Anything that a shot can hit.</summary>
public interface ITarget
{
    double X { get; }
    double Y { get; }
    double Radius { get; }
    bool Alive { get; }
    void TakeDamage(double amount);
}
