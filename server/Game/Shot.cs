namespace Asteroids.Server.Game;

/// <summary>A cluster bomb splits into bomblets, and they split into fragments.</summary>
public enum ShotKind { Basic, Heavy, Bomb, Fragment, Bomblet, Missile }

/// <param name="Speed">Units per second, on top of the speed of whatever fired it.</param>
/// <param name="Lifetime">Seconds until it burns out.</param>
/// <param name="TurnRate">How sharply it turns after a target, in radians per second. Most shots fly straight.</param>
public sealed record ShotClass(double Speed, double Lifetime, double Damage, double Radius, double TurnRate = 0)
{
    private static readonly ShotClass[] All =
    [
        new(Speed: 750, Lifetime: 1.0, Damage: Shot.Damage, Radius: 4),
        new(Speed: 750, Lifetime: 1.0, Damage: 3 * Shot.Damage, Radius: 6),
        // A bomb and its bomblets do no damage themselves. All of it is in the fragments.
        new(Speed: 430, Lifetime: 0.4, Damage: 0, Radius: 9),
        // Much longer, and they would reach a base from where its gun doesn't answer.
        new(Speed: 430, Lifetime: 0.8, Damage: Shot.Damage, Radius: 4),
        new(Speed: 430, Lifetime: 0.4, Damage: 0, Radius: 6),
        // Between the basic gun and the heavy shots. It turns so slowly that a ship that moves aside in time gets away.
        new(Speed: 500, Lifetime: 1.5, Damage: 2 * Shot.Damage, Radius: 5, TurnRate: 1.2),
    ];

    public static ShotClass Of(ShotKind kind) => All[(int)kind];
}

/// <summary>A shot in flight. It keeps its speed until it hits something or burns out, and its direction too, unless it is a missile.</summary>
/// <param name="owner">The ship that fired it, or null for the gun of a base.</param>
/// <param name="damage">Leave it out for what this kind of shot normally takes.</param>
public sealed class Shot(Ship? owner, int side, int color, double x, double y, double velocityX, double velocityY, ShotKind kind, double? damage = null)
{
    public Shot(Ship owner, double x, double y, double velocityX, double velocityY, ShotKind kind = ShotKind.Basic)
        : this(owner, owner.Side, owner.Color, x, y, velocityX, velocityY, kind) { }

    /// <summary>Damage of an ordinary shot. Rocks count their strength in these.</summary>
    public const double Damage = 10.0;

    public Ship? Owner { get; } = owner;
    private int Side => Owner?.Side ?? side;
    /// <summary>Kept here so that a shot doesn't change when its owner picks another color.</summary>
    public int Color { get; } = color;
    public ShotKind Kind { get; } = kind;
    public ShotClass Class => ShotClass.Of(Kind);
    public double X { get; private set; } = x;
    public double Y { get; private set; } = y;
    public double VelocityX { get; private set; } = velocityX;
    public double VelocityY { get; private set; } = velocityY;
    public double Age { get; private set; }

    /// <summary>Moves the shot. Returns false when it hit something or burnt out, and should be removed.</summary>
    public bool Step(double seconds, IEnumerable<ITarget> targets, double worldWidth, double worldHeight)
    {
        if (Class.TurnRate > 0) TurnToTarget(seconds, targets, worldWidth, worldHeight);
        var (moveX, moveY) = (VelocityX * seconds, VelocityY * seconds);
        ITarget? hit = null;
        var first = 1.0;
        foreach (var target in targets)
        {
            // Shots pass through teammates and their monsters, and through the ship that fired them.
            if (!target.Solid || target.Team == Side) continue;
            // What a drone fires passes over its own base too. A base can't tell who it comes from, so it would be damaged.
            if (Owner is null && target is HomeBase home && home.Side == Side) continue;
            // Check the whole path of this tick, because a fast shot could otherwise jump past its target.
            var along = Collisions.FirstTouch(
                WrapMath.Delta(X, target.X, worldWidth), WrapMath.Delta(Y, target.Y, worldHeight),
                moveX, moveY, target.Radius + Class.Radius);
            if (along is { } distance && (hit is null || distance < first)) (hit, first) = (target, distance);
        }

        // Stop where it hit, so that a bomb bursts outside its target.
        X = WrapMath.Wrap(X + moveX * first, worldWidth);
        Y = WrapMath.Wrap(Y + moveY * first, worldHeight);
        Age += seconds;
        hit?.TakeDamage(damage ?? Class.Damage * (Owner?.PowerAgainst(hit) ?? 1), Owner);
        return hit is null && Age < Class.Lifetime;
    }

    /// <summary>How far to the side of its path a missile looks for a target, in radians.</summary>
    private const double Cone = 0.6;
    private const double Sight = 600;
    private ITarget? _prey;

    /// <summary>
    /// Turns a little towards what it is after. That is the nearest ship or monster in front of it, or a rock if there is none.
    /// It flies on when it has missed, and takes whatever is in front of it then.
    /// </summary>
    private void TurnToTarget(double seconds, IEnumerable<ITarget> targets, double worldWidth, double worldHeight)
    {
        var angle = Math.Atan2(VelocityY, VelocityX);
        (double Distance, double Off) Look(ITarget target)
        {
            var (dx, dy) = (WrapMath.Delta(X, target.X, worldWidth), WrapMath.Delta(Y, target.Y, worldHeight));
            return (Math.Sqrt(dx * dx + dy * dy), Math.IEEERemainder(Math.Atan2(dy, dx) - angle, 2 * Math.PI));
        }
        bool Sees(ITarget target) => target.Solid && target.Team != Side && Look(target) is var (distance, off) && distance < Sight && Math.Abs(off) < Cone;

        var choices = targets.Where(t => t is Ship or MonsterPart or Fighter or Rock).ToList();
        if (_prey is null || !choices.Contains(_prey) || !Sees(_prey))
            _prey = choices.Where(Sees).OrderBy(t => t is Rock).ThenBy(t => Look(t).Distance).FirstOrDefault();
        if (_prey is null) return;

        var most = Class.TurnRate * seconds;
        angle += Math.Clamp(Look(_prey).Off, -most, most);
        var speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
        (VelocityX, VelocityY) = (Math.Cos(angle) * speed, Math.Sin(angle) * speed);
    }

    /// <summary>
    /// What is left when it is gone. A bomb splits into bomblets, and each of them into fragments, when the time is up or it hits something.
    /// The pieces fan out but keep flying forward, so that they rain down on what was in front.
    /// </summary>
    public IEnumerable<Shot> Burst()
    {
        var (piece, count, spread) = Kind switch
        {
            ShotKind.Bomb => (ShotKind.Bomblet, Bomblets, 0.3),
            ShotKind.Bomblet => (ShotKind.Fragment, Fragments, 0.24),
            _ => (Kind, 0, 0),
        };
        var (angle, speed) = (Math.Atan2(VelocityY, VelocityX), Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY));
        for (var i = 0; i < count; i++)
        {
            var way = angle + spread * (2.0 * i / (count - 1) - 1);
            // Fragments differ in speed, so that they come as a shower and not in a line.
            var pace = piece == ShotKind.Fragment ? speed * (0.85 + 0.12 * (i * 3 % 4)) : speed;
            yield return new Shot(Owner, Side, Color, X, Y, Math.Cos(way) * pace, Math.Sin(way) * pace, piece);
        }
    }

    public const int Bomblets = 5;
    public const int Fragments = 4; // from each bomblet
}

/// <summary>A laser beam. It hits everything in its way at once, and is only kept so that players see it.</summary>
public sealed class Beam(int color, double x, double y, double angle, double length)
{
    public const double Lifetime = 0.2;

    public int Color { get; } = color;
    public double X { get; } = x;
    public double Y { get; } = y;
    public double Angle { get; } = angle;
    public double Length { get; } = length;
    public double Age { get; set; }
}
