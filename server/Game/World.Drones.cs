namespace Asteroids.Server.Game;

/// <summary>The part of the rules that is about the drones of the home bases.</summary>
public sealed partial class World
{
    private IEnumerable<Drone> Drones => Bases.SelectMany(home => home.Drones.Flying);

    private void StepDrones(HomeBase home, double seconds)
    {
        foreach (var drone in home.Drones.Flying.Where(d => !d.Alive)) Reward(drone);
        home.Drones.Step(this, OnlySide is not { } only || only == home.Side, seconds, random);
    }

    /// <summary>A shot from a drone. It passes through its own team and base.</summary>
    internal void FireFor(HomeBase home, double x, double y, double angle, double damage) => FireSmall(home.Side, home.Color, x, y, angle, damage);

    private void FireSmall(int side, int color, double x, double y, double angle, double damage)
    {
        var speed = ShotClass.Of(ShotKind.Basic).Speed;
        _shots.Add(new Shot(null, side, color, WrapMath.Wrap(x, Width), WrapMath.Wrap(y, Height),
            Math.Cos(angle) * speed, Math.Sin(angle) * speed, ShotKind.Basic, damage));
    }

    /// <summary>For a destroyed Stinger or drone.</summary>
    private void Reward(Fighter fighter)
    {
        if (fighter.KilledBy is not { } killer) return;
        killer.Score += Fighter.Score;
        Teach(killer, Fighter.Experience);
        var angle = (random?.NextDouble() ?? 0) * 2 * Math.PI;
        _pickups.Add(new Pickup(_nextPickupId++, PickupKind.Coin, Fighter.Coins, fighter.X, fighter.Y, Math.Cos(angle) * 25, Math.Sin(angle) * 25));
    }

    /// <summary>How something moves, or zero for what stands still.</summary>
    internal static (double X, double Y) VelocityOf(ITarget target) => target switch
    {
        Ship s => (s.VelocityX, s.VelocityY),
        Rock r => (r.VelocityX, r.VelocityY),
        MonsterPart p => (p.Monster.VelocityX, p.Monster.VelocityY),
        Fighter f => (f.VelocityX, f.VelocityY),
        _ => (0.0, 0.0),
    };
}
