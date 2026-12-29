using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class RockTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800, new Random(1));

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    /// <summary>Breaks every rock there is, and lets the world split them.</summary>
    private void BreakAll()
    {
        foreach (var rock in _world.Rocks) rock.TakeDamage(1000);
        _world.Step(Tick);
    }

    [Fact]
    public void An_empty_game_has_no_rocks_and_the_first_wave_comes_after_someone_joins()
    {
        Run(10);
        Assert.Empty(_world.Rocks);

        _world.AddShip();
        Run(World.WaveDelay + 0.1);
        Assert.Equal(1, _world.Wave);
        Assert.NotEmpty(_world.Rocks);
        Assert.All(_world.Rocks, r => Assert.Equal(0, r.Size));
    }

    [Fact]
    public void New_rocks_do_not_appear_on_top_of_ships()
    {
        for (var i = 0; i < World.MaxShips; i++) _world.AddShip();
        while (_world.Wave == 0) _world.Step(Tick);
        foreach (var rock in _world.Rocks)
        foreach (var ship in _world.Ships)
        {
            var distance = Math.Sqrt(Math.Pow(WrapMath.Delta(rock.X, ship.X, 3200), 2) + Math.Pow(WrapMath.Delta(rock.Y, ship.Y, 1800), 2));
            Assert.True(distance > 300, $"only {distance} away");
        }
    }

    [Fact]
    public void One_huge_rock_becomes_two_then_four_then_eight_and_then_nothing()
    {
        _world.AddShip();
        while (_world.Wave == 0) _world.Step(Tick);
        var huge = _world.Rocks.Count;

        foreach (var (size, count) in new[] { (1, 2), (2, 4), (3, 8) })
        {
            BreakAll();
            Assert.Equal(huge * count, _world.Rocks.Count);
            Assert.All(_world.Rocks, r => Assert.Equal(size, r.Size));
        }
        BreakAll();
        Assert.Empty(_world.Rocks);

        // The next wave is larger.
        while (_world.Wave == 1) _world.Step(Tick);
        Assert.True(_world.Rocks.Count > huge);
    }

    [Fact]
    public void A_huge_rock_takes_four_shots()
    {
        var shooter = new Ship(1, 0);
        var rock = new Rock(1, 0, 500, 500, 0, 0);
        for (var hits = 1; hits <= 4; hits++)
        {
            Assert.True(rock.Alive);
            Assert.False(new Shot(shooter, 400, 500, 750, 0).Step(1, [rock], 3200, 1800));
        }
        Assert.False(rock.Alive);
    }

    [Fact]
    public void A_ship_that_hits_a_rock_bounces_off_and_both_are_hurt_once()
    {
        var ship = new Ship(1, 0) { X = 440, Y = 500, VelocityX = 300 };
        var rock = new Rock(1, 0, 510, 500, 0, 0);
        for (var i = 0; i < 30; i++)
        {
            Collisions.Bounce(ship, rock, 3200, 1800);
            ship.Step(Tick, 3200, 1800);
            rock.Step(Tick, 3200, 1800);
        }
        Assert.Equal(100 - RockSize.All[0].ShipDamage, ship.Health);
        Assert.Equal(3 * Shot.Damage, rock.Health);
        Assert.True(ship.VelocityX < 0);
        Assert.InRange(rock.VelocityX, 1, 100); // Pushed a little, because it is much heavier.
    }

    [Fact]
    public void A_destroyed_ship_comes_back_somewhere_new_with_room_around_it()
    {
        var ship = _world.AddShip()!;
        var other = _world.AddShip()!;
        while (_world.Wave == 0) _world.Step(Tick);

        var places = new HashSet<(double, double)>();
        for (var i = 0; i < 5; i++)
        {
            // Damage does nothing until the ship is solid again.
            while (!ship.Solid) _world.Step(Tick);
            ship.TakeDamage(1000);
            while (!ship.Ghost) _world.Step(Tick);
            places.Add((ship.X, ship.Y));
            foreach (var thing in _world.Rocks.Append<ITarget>(other))
            {
                var distance = Math.Sqrt(Math.Pow(WrapMath.Delta(thing.X, ship.X, 3200), 2) + Math.Pow(WrapMath.Delta(thing.Y, ship.Y, 1800), 2));
                Assert.True(distance > 250, $"only {distance} away");
            }
        }
        Assert.Equal(5, places.Count);
    }

    [Fact]
    public void The_game_starts_over_when_everyone_has_left()
    {
        var ship = _world.AddShip()!;
        while (_world.Wave == 0) _world.Step(Tick);
        _world.RemoveShip(ship);
        Run(0.1);
        Assert.Equal(0, _world.Wave);
        Assert.Empty(_world.Rocks);
    }
}
