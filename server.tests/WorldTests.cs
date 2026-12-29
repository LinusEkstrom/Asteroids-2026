using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class WorldTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800);

    [Fact]
    public void Thrust_moves_a_new_ship_upwards()
    {
        var ship = _world.AddShipInSpace();
        var (x, y) = (ship.X, ship.Y);
        ship.Input = new ShipInput(false, false, Thrust: true);
        for (var i = 0; i < 30; i++) _world.Step(Tick);
        Assert.Equal(x, ship.X, 6);
        Assert.True(ship.Y < y);
    }

    [Fact]
    public void A_ship_keeps_drifting_after_thrust_stops_but_slows_down()
    {
        var ship = _world.AddShipInSpace();
        ship.VelocityX = 200;
        _world.Step(Tick);
        Assert.InRange(ship.VelocityX, 190, 199.99);
    }

    [Fact]
    public void Braking_slows_the_ship_to_a_standstill_and_never_reverses_it()
    {
        var ship = _world.AddShipInSpace();
        (ship.VelocityX, ship.VelocityY) = (-300, 200); // Not the way the ship points.
        ship.Input = new ShipInput(false, false, false, Brake: true);
        var speed = double.MaxValue;
        for (var i = 0; i < 120; i++)
        {
            _world.Step(Tick);
            var now = Math.Sqrt(ship.VelocityX * ship.VelocityX + ship.VelocityY * ship.VelocityY);
            Assert.True(now < speed || now == 0);
            Assert.True(ship.VelocityX <= 0 && ship.VelocityY >= 0);
            speed = now;
        }
        Assert.Equal(0, speed);
    }

    [Fact]
    public void Speed_never_exceeds_the_maximum()
    {
        var ship = _world.AddShipInSpace();
        ship.Input = new ShipInput(false, false, Thrust: true);
        for (var i = 0; i < 600; i++)
        {
            _world.Step(Tick);
            Assert.True(Math.Sqrt(ship.VelocityX * ship.VelocityX + ship.VelocityY * ship.VelocityY) <= Ship.MaxSpeed + 1e-6);
        }
    }

    [Theory]
    [InlineData(3199, 900, 300, 0)]
    [InlineData(1, 900, -300, 0)]
    [InlineData(1600, 1799, 0, 300)]
    [InlineData(1600, 1, 0, -300)]
    public void Crossing_an_edge_brings_the_ship_in_on_the_other_side(double x, double y, double vx, double vy)
    {
        var ship = _world.AddShipInSpace();
        (ship.X, ship.Y, ship.VelocityX, ship.VelocityY) = (x, y, vx, vy);
        _world.Step(Tick);
        Assert.InRange(ship.X, 0, 3199.999);
        Assert.InRange(ship.Y, 0, 1799.999);
        Assert.True(Math.Abs(ship.X - x) > 3000 || Math.Abs(ship.Y - y) > 1700);
    }

    [Fact]
    public void Ships_start_apart_and_the_ninth_is_refused()
    {
        for (var i = 0; i < World.MaxShips; i++) Assert.NotNull(_world.AddShip());
        Assert.Null(_world.AddShip());

        foreach (var a in _world.Ships)
        foreach (var b in _world.Ships.Where(s => s != a))
            Assert.True(Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)) > 100);
    }

    [Fact]
    public void Two_ships_never_get_the_same_color()
    {
        var a = _world.AddShipInSpace();
        var b = _world.AddShipInSpace();
        Assert.False(_world.TrySetColor(b, a.Color));
        Assert.True(_world.TrySetColor(b, 5));
        Assert.True(_world.TrySetColor(b, 5)); // Keeping your own color is fine.
        Assert.False(_world.TrySetColor(b, 8));
        Assert.False(_world.TrySetColor(b, -1));

        while (_world.AddShip() is not null) { }
        Assert.Equal(World.MaxShips, _world.Ships.Select(s => s.Color).Distinct().Count());
    }

    [Fact]
    public void A_higher_level_has_more_health_and_switching_does_not_repair()
    {
        var ship = _world.AddShipInSpace();
        ship.TakeDamage(50);
        ship.SetLevel(2);
        Assert.Equal((100, 200), (ship.Health, ship.MaxHealth));
        ship.SetLevel(0);
        Assert.Equal((50, 100), (ship.Health, ship.MaxHealth));
        ship.SetLevel(7);
        Assert.Equal(0, ship.Level);
    }

    [Fact]
    public void Each_level_is_tougher_but_bigger_and_slower_to_speed_up_and_brake()
    {
        double SpeedAfter(int level, double from, ShipInput input)
        {
            var ship = new Ship(1, 0) { VelocityY = -from, Input = input };
            ship.SetLevel(level);
            for (var i = 0; i < 30; i++) ship.Step(Tick, 3200, 1800);
            return Math.Abs(ship.VelocityY);
        }

        for (var level = 1; level < ShipClass.Levels.Length; level++)
        {
            var (small, big) = (ShipClass.Levels[level - 1], ShipClass.Levels[level]);
            Assert.True(big.Health > small.Health && big.Radius > small.Radius);

            var thrust = new ShipInput(false, false, Thrust: true);
            Assert.True(SpeedAfter(level, 0, thrust) < SpeedAfter(level - 1, 0, thrust));
            var brake = new ShipInput(false, false, false, Brake: true);
            Assert.True(SpeedAfter(level, 400, brake) > SpeedAfter(level - 1, 400, brake));
        }
    }

    [Fact]
    public void A_place_is_free_again_when_a_ship_leaves()
    {
        for (var i = 0; i < World.MaxShips; i++) _world.AddShip();
        var gone = _world.Ships[3];
        _world.RemoveShip(gone);
        Assert.Equal(gone.Color, _world.AddShip()!.Color);
    }
}
