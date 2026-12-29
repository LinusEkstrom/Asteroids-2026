using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class CollisionTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800);
    private readonly Ship _a;
    private readonly Ship _b;

    public CollisionTests()
    {
        _a = _world.AddShipInSpace();
        _b = _world.AddShipInSpace();
    }

    private void Meet(double aX, double bX, double aSpeed, double bSpeed)
    {
        (_a.X, _a.Y, _a.VelocityX) = (aX, 900, aSpeed);
        (_b.X, _b.Y, _b.VelocityX) = (bX, 900, bSpeed);
    }

    private double Distance => Math.Abs(WrapMath.Delta(_a.X, _b.X, 3200));

    [Theory]
    [InlineData(1000, 1040)]
    [InlineData(3190, 30)] // Across the edge of the world.
    public void Ships_that_meet_bounce_apart_and_both_lose_health(double aX, double bX)
    {
        Meet(aX, bX, 300, -300);
        for (var i = 0; i < 10; i++) _world.Step(Tick);
        Assert.True(_a.VelocityX < 0 && _b.VelocityX > 0);
        Assert.True(Distance > _a.Class.Radius + _b.Class.Radius);
        Assert.InRange(_a.Health, 60, 70); // One hit of about 36, not one per tick.
        Assert.Equal(_a.Health, _b.Health, 6);
    }

    [Fact]
    public void A_harder_crash_costs_more_and_a_gentle_bump_costs_nothing()
    {
        Meet(1000, 1036.4, 15, -15);
        _world.Step(Tick);
        _world.Step(Tick);
        _world.Step(Tick);
        _world.Step(Tick);
        Assert.True(_a.VelocityX < 0);
        Assert.Equal(100, _a.Health);

        Meet(1000, 1036.4, 100, -100);
        _world.Step(Tick);
        var afterSmall = _a.Health;
        Meet(1000, 1036.4, 400, -400);
        _world.Step(Tick);
        Assert.True(100 - afterSmall > 0);
        Assert.True(afterSmall - _a.Health > 100 - afterSmall);
    }

    [Fact]
    public void Ships_on_exactly_the_same_spot_are_separated()
    {
        Meet(1000, 1000, 0, 0);
        _world.Step(Tick);
        Assert.Equal(_a.Class.Radius + _b.Class.Radius, Distance, 6);
    }

    [Fact]
    public void A_shield_takes_the_damage_first()
    {
        _a.Shield = 50;
        _a.TakeDamage(30);
        Assert.Equal((100, 20), (_a.Health, _a.Shield));
        _a.TakeDamage(30);
        Assert.Equal((90, 0), (_a.Health, _a.Shield));
    }

    [Fact]
    public void Ships_and_shots_pass_through_a_protected_ship()
    {
        ComeBack(_a);
        Meet(1000, 1030, 0, -200);
        _b.InBase = false; // It has just been moved out of its base.
        _world.Step(Tick);
        Assert.Equal(-200, _b.VelocityX, 1.5);
        Assert.Equal((100, 100), (_a.Health, _b.Health));

        Assert.True(new Shot(_b, 1000, 1000, 0, -6000).Step(Tick, [_a], 3200, 1800));
        Assert.Equal(100, _a.Health);
    }

    [Fact]
    public void A_ship_stays_protected_until_it_is_clear_of_everything()
    {
        ComeBack(_a);
        Meet(1000, 1010, 0, 0);
        Run(Ship.ProtectedSeconds + 1);
        Assert.False(_a.Solid);

        _b.X = 2000;
        Run(0.1);
        Assert.True(_a.Solid);
        Assert.Equal(100, _a.Health);
    }

    private void ComeBack(Ship ship)
    {
        ship.TakeDamage(1000);
        while (!ship.Alive) _world.Step(Tick);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    [Fact]
    public void A_crash_is_noticed_once_and_is_stronger_when_it_is_harder()
    {
        Meet(1000, 1030, 0, -100);
        _world.Step(Tick);
        var soft = Assert.Single(_world.Crashes);
        Assert.Equal([_a.Id, _b.Id], soft.Ships);
        Assert.InRange(soft.X, 1000, 1030);

        // Pushed together again at once, as when they rub against each other.
        Meet(1000, 1030, 0, -100);
        _world.Step(Tick);
        Assert.Single(_world.Crashes);

        Run(1);
        Assert.Empty(_world.Crashes);
        Meet(1000, 1030, 200, -200);
        _a.InBase = false; // It drifted in.
        _world.Step(Tick);
        Assert.True(Assert.Single(_world.Crashes).Strength > soft.Strength);
    }

    [Fact]
    public void Hitting_the_other_base_is_a_crash_too()
    {
        Meet(2400 - HomeBase.Size - 20, 100, 300, 0);
        _world.Step(Tick);
        Assert.Contains(_world.Crashes, c => c.Ships.SequenceEqual([_a.Id]));
    }
}
