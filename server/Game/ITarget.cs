namespace Asteroids.Server.Game;

/// <summary>Anything that a shot can hit.</summary>
public interface ITarget
{
    double X { get; }
    double Y { get; }
    double Radius { get; }
    /// <summary>False while it is destroyed or protected. Everything passes straight through it then.</summary>
    bool Solid { get; }
    /// <summary>The team whose shots pass through it, if there is one.</summary>
    int? Team => null;
    /// <param name="by">Who fired, and gets the points if this destroys it.</param>
    void TakeDamage(double amount, Ship? by = null);
}
