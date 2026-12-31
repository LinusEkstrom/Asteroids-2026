namespace Asteroids.Server.Game;

/// <summary>
/// A small fighter without a pilot: a Stinger of the space station, or a drone of a home base.
/// It circles what it defends, and flies out at its prey, fires, and swings away before it gets too close.
/// </summary>
public abstract class Fighter : ITarget
{
    public const double FullHealth = 30;
    public const int Score = 25;                  // for whoever destroys it
    public const int Experience = 10;
    public const int Coins = 5;
    protected const double Damage = 5;            // on hard
    protected const double Nose = 18;             // from its middle to where its shots leave
    private const double Speed = 300;             // on hard
    private const double TurnRate = 3.2;          // radians per second
    private const double Circle = 215;            // when it is calm
    private const double TooClose = 130;          // then it swings away
    private const double SwingSeconds = 0.9;
    private const double Sight = 430;             // how near it wants to be to fire
    private const double FirePause = 1.2;         // seconds

    /// <summary>How far off it may aim, in radians, for each difficulty.</summary>
    private static readonly double[] AimError = [0.35, 0.28, 0.22, 0.17, 0.12];

    private double _swinging;
    private double _untilFire = FirePause;

    /// <param name="home">What it defends, and where it is launched.</param>
    protected Fighter(int id, ITarget home, double angle) => (Id, X, Y, Angle) = (id, home.X, home.Y, angle);

    public int Id { get; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public double Angle { get; private set; }
    public double VelocityX { get; private set; }
    public double VelocityY { get; private set; }
    public double Radius => 13;
    public double Health { get; private set; } = FullHealth;
    public bool Alive => Health > 0;
    public bool Solid => Alive;
    public abstract int? Team { get; }
    /// <summary>The ship that destroyed it, if it was a ship.</summary>
    public Ship? KilledBy { get; private set; }

    public void TakeDamage(double amount, Ship? by = null)
    {
        if (!Alive) return;
        Health = Math.Max(0, Health - amount);
        if (by is null) return;
        WasHitBy(by);
        if (!Alive) KilledBy = by;
    }

    protected abstract void WasHitBy(Ship by);

    /// <summary>Moves it. Returns the direction to fire in, or null when it doesn't fire now.</summary>
    /// <param name="random">Leave it out for one that always aims right.</param>
    protected double? Fly(World world, ITarget home, ITarget? prey, double seconds, Random? random)
    {
        (_swinging, _untilFire) = (_swinging - seconds, _untilFire - seconds);
        var speed = Speed * MonsterSkill.Of(world.Difficulty).Speed;
        double wanted;
        double? fire = null;
        if (prey is null)
        {
            // Around its home, nearer or farther depending on where it is.
            var (outX, outY) = (WrapMath.Delta(home.X, X, world.Width), WrapMath.Delta(home.Y, Y, world.Height));
            var away = Math.Sqrt(outX * outX + outY * outY) - Circle;
            wanted = (away < -Circle + 5 ? Angle : Math.Atan2(outY, outX)) + Math.PI / 2 * (1 + Math.Clamp(away / 90, -1, 1));
            speed *= 0.6;
        }
        else
        {
            var (dx, dy) = (WrapMath.Delta(X, prey.X, world.Width), WrapMath.Delta(Y, prey.Y, world.Height));
            var distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance < TooClose) _swinging = SwingSeconds;
            var flight = distance / ShotClass.Of(ShotKind.Basic).Speed;
            var (preyX, preyY) = World.VelocityOf(prey);
            var aim = Math.Atan2(dy + preyY * flight, dx + preyX * flight);
            // Each swings to its own side, so that they don't fly on top of each other.
            wanted = aim + (_swinging > 0 ? Id % 2 == 0 ? 2.3 : -2.3 : 0);
            if (_swinging <= 0 && _untilFire <= 0 && distance < Sight && Math.Abs(WrapMath.Delta(Angle, aim, 2 * Math.PI)) < 0.3)
            {
                fire = aim + ((random?.NextDouble() ?? 0.5) * 2 - 1) * AimError[(int)world.Difficulty];
                _untilFire = FirePause * (0.8 + (random?.NextDouble() ?? 0.5) * 0.4);
            }
        }

        var most = TurnRate * seconds;
        Angle = WrapMath.Wrap(Angle + Math.Clamp(WrapMath.Delta(Angle, wanted, 2 * Math.PI), -most, most), 2 * Math.PI);
        (VelocityX, VelocityY) = (Math.Cos(Angle) * speed, Math.Sin(Angle) * speed);
        (X, Y) = (WrapMath.Wrap(X + VelocityX * seconds, world.Width), WrapMath.Wrap(Y + VelocityY * seconds, world.Height));
        return fire;
    }
}
