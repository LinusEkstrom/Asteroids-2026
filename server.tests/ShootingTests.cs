using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class ShootingTests
{
    private const double Tick = 1.0 / 60;
    private static readonly ShipInput Fire = new(false, false, false, Fire: true);
    private readonly World _world = new(3200, 1800);
    private readonly Ship _shooter;
    private readonly Ship _target;

    public ShootingTests()
    {
        _shooter = _world.AddShipInSpace();
        _target = _world.AddShipInSpace();
        _shooter.Hero = Hero.Vega; // The others don't do the same damage everywhere.
        Place(_shooter, 1000, 900);
        Place(_target, 1000, 1500); // Behind the shooter, who points up.
    }

    private static void Place(Ship ship, double x, double y) => (ship.X, ship.Y) = (x, y);

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    [Fact]
    public void Holding_fire_shoots_at_a_steady_rate()
    {
        _shooter.Input = Fire;
        Run(0.95);
        Assert.Equal(5, _world.Shots.Count); // At 0, 0.2, 0.4, 0.6 and 0.8 seconds.
    }

    [Fact]
    public void A_tap_shorter_than_a_tick_still_fires_once()
    {
        _shooter.Input = Fire;
        _shooter.Input = default;
        Run(0.5);
        Assert.Single(_world.Shots);
    }

    [Theory]
    [InlineData(600)]  // Straight ahead.
    [InlineData(1790)] // Across the edge of the world, from y = 200.
    public void A_shot_hits_the_ship_in_front_once(double targetY)
    {
        if (targetY > 900) Place(_shooter, 1000, 200);
        Place(_target, 1000, targetY);
        _shooter.Input = Fire;
        _shooter.Input = default;
        Run(1);
        Assert.Equal(100 - Shot.Damage, _target.Health);
        Assert.Equal(_shooter.MaxHealth, _shooter.Health);
        Assert.Empty(_world.Shots);
    }

    [Fact]
    public void A_shot_that_hits_nothing_burns_out()
    {
        _shooter.Input = Fire;
        _shooter.Input = default;
        Run(ShotClass.Of(ShotKind.Basic).Lifetime + 0.1);
        Assert.Empty(_world.Shots);
        Assert.Equal(100, _target.Health);
    }

    [Fact]
    public void A_shot_does_not_pass_through_a_ship_between_two_ticks()
    {
        var shot = new Shot(_shooter, 1000, 900, 0, -60000); // 1000 units in one tick.
        Place(_target, 1000, 400);
        Assert.False(shot.Step(Tick, _world.Ships, 3200, 1800));
        Assert.Equal(100 - Shot.Damage, _target.Health);
    }

    [Fact]
    public void Enough_hits_destroy_a_ship_and_a_destroyed_ship_cannot_shoot()
    {
        Place(_target, 1000, 700);
        _shooter.Input = Fire;
        Run(2.5);
        Assert.False(_target.Alive);

        _shooter.Input = default;
        Run(0.4);
        _target.Input = Fire;
        Run(0.1);
        Assert.DoesNotContain(_world.Shots, s => s.Owner == _target);
    }
}
