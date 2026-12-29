namespace Asteroids.Server.Game;

public static class Collisions
{
    private const double Bounciness = 0.9;        // 1 keeps all the speed, 0 keeps none
    private const double DamagePerSpeed = 0.06;   // a head-on crash at full speed costs about 60 health
    private const double HarmlessSpeed = 40.0;    // gentle bumps cost nothing

    /// <summary>
    /// How far along a straight move, from 0 to 1, a point first comes within radius of a circle's centre,
    /// or null if it never does. The centre is given relative to where the point starts.
    /// </summary>
    public static double? FirstTouch(double centerX, double centerY, double moveX, double moveY, double radius)
    {
        var c = centerX * centerX + centerY * centerY - radius * radius;
        if (c <= 0) return 0; // Already touching.

        var a = moveX * moveX + moveY * moveY;
        var b = centerX * moveX + centerY * moveY;
        var d = b * b - a * c;
        if (b <= 0 || d < 0) return null; // Moving away, or passing by.
        var along = (b - Math.Sqrt(d)) / a;
        return along <= 1 ? along : null;
    }

    /// <summary>Makes two overlapping ships bounce apart. It hurts both, more the harder they hit, unless they are teammates.</summary>
    public static void Bounce(Ship a, Ship b, double worldWidth, double worldHeight)
    {
        if (!a.Solid || !b.Solid) return;

        var dx = WrapMath.Delta(a.X, b.X, worldWidth);
        var dy = WrapMath.Delta(a.Y, b.Y, worldHeight);
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var overlap = a.Radius + b.Radius - distance;
        if (overlap <= 0) return;

        // The direction from a to b. Any direction will do if they are on exactly the same spot.
        var (nx, ny) = distance > 0 ? (dx / distance, dy / distance) : (1.0, 0.0);

        a.X = WrapMath.Wrap(a.X - nx * overlap / 2, worldWidth);
        a.Y = WrapMath.Wrap(a.Y - ny * overlap / 2, worldHeight);
        b.X = WrapMath.Wrap(b.X + nx * overlap / 2, worldWidth);
        b.Y = WrapMath.Wrap(b.Y + ny * overlap / 2, worldHeight);

        // How fast they approach each other. Sliding past sideways doesn't count.
        var impact = (a.VelocityX - b.VelocityX) * nx + (a.VelocityY - b.VelocityY) * ny;
        if (impact <= 0) return;

        // Ships weigh the same, so each takes half of the change in speed.
        var push = impact * (1 + Bounciness) / 2;
        a.VelocityX -= push * nx;
        a.VelocityY -= push * ny;
        b.VelocityX += push * nx;
        b.VelocityY += push * ny;

        if (impact < HarmlessSpeed || a.Side == b.Side) return;
        a.TakeDamage(impact * DamagePerSpeed);
        b.TakeDamage(impact * DamagePerSpeed);
    }

    /// <summary>Makes a ship bounce off a rock. The ship is hurt, and the rock takes one hit.</summary>
    public static void Bounce(Ship ship, Rock rock, double worldWidth, double worldHeight)
    {
        if (!ship.Solid || !rock.Solid) return;

        var dx = WrapMath.Delta(ship.X, rock.X, worldWidth);
        var dy = WrapMath.Delta(ship.Y, rock.Y, worldHeight);
        var distance = Math.Sqrt(dx * dx + dy * dy);
        var overlap = ship.Radius + rock.Radius - distance;
        if (overlap <= 0) return;

        var (nx, ny) = distance > 0 ? (dx / distance, dy / distance) : (1.0, 0.0);
        ship.X = WrapMath.Wrap(ship.X - nx * overlap, worldWidth);
        ship.Y = WrapMath.Wrap(ship.Y - ny * overlap, worldHeight);

        var impact = (ship.VelocityX - rock.VelocityX) * nx + (ship.VelocityY - rock.VelocityY) * ny;
        if (impact <= 0) return;

        // Weight follows area, so a huge rock hardly moves while a tiny one is knocked away.
        var shipWeight = ship.Radius * ship.Radius;
        var rockWeight = rock.Radius * rock.Radius;
        var push = impact * (1 + Bounciness) / (shipWeight + rockWeight);
        ship.VelocityX -= push * rockWeight * nx;
        ship.VelocityY -= push * rockWeight * ny;
        rock.VelocityX += push * shipWeight * nx;
        rock.VelocityY += push * shipWeight * ny;

        if (impact < HarmlessSpeed) return;
        ship.TakeDamage(rock.Class.ShipDamage);
        rock.TakeDamage(Shot.Damage);
    }
}
