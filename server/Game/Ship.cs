namespace Asteroids.Server.Game;

/// <summary>
/// The controls held down right now. The game steers a ship only through this,
/// so an AI pilot can fill it in just as a player's browser does.
/// </summary>
public readonly record struct ShipInput(bool Left, bool Right, bool Thrust, bool Brake = false);

public sealed class Ship(int id, int color)
{
    public const double TurnSpeed = 4.0;       // radians per second
    public const double Acceleration = 420.0;  // units per second, per second
    public const double Braking = 420.0;       // units per second, per second
    public const double Drag = 0.35;           // share of the speed lost per second, roughly
    public const double MaxSpeed = 520.0;      // units per second

    public int Id { get; } = id;
    public int Color { get; } = color;
    public ShipInput Input { get; set; }

    public double X { get; set; }
    public double Y { get; set; }
    public double VelocityX { get; set; }
    public double VelocityY { get; set; }

    /// <summary>Radians. 0 points right and, because y grows downwards, -π/2 points up.</summary>
    public double Angle { get; set; } = -Math.PI / 2;

    public void Step(double seconds, double worldWidth, double worldHeight)
    {
        if (Input.Left) Angle -= TurnSpeed * seconds;
        if (Input.Right) Angle += TurnSpeed * seconds;
        Angle = Math.IEEERemainder(Angle, 2 * Math.PI);

        if (Input.Thrust)
        {
            VelocityX += Math.Cos(Angle) * Acceleration * seconds;
            VelocityY += Math.Sin(Angle) * Acceleration * seconds;
        }

        var scale = Math.Exp(-Drag * seconds);
        var speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY) * scale;
        if (speed > MaxSpeed) scale *= MaxSpeed / speed;

        // The brakes work against the direction of travel, whichever way the ship points, and stop at standstill.
        if (Input.Brake && speed > 0) scale *= Math.Max(0, 1 - Braking * seconds / Math.Min(speed, MaxSpeed));
        VelocityX *= scale;
        VelocityY *= scale;

        X = WrapMath.Wrap(X + VelocityX * seconds, worldWidth);
        Y = WrapMath.Wrap(Y + VelocityY * seconds, worldHeight);
    }
}
