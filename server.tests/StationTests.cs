using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class StationTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800, new Random(1));
    private readonly Ship _ship;
    private readonly Ship _other;

    public StationTests()
    {
        _world.SetDifficulty(Difficulty.Hard);
        _ship = _world.AddShipInSpace(0);
        _other = _world.AddShipInSpace(1);
        (_ship.X, _ship.Y, _ship.Angle) = (1600, 400, -Math.PI / 2);
        (_other.X, _other.Y) = (1600, 1000);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    /// <summary>A station that is there already, at the top of the world in the middle.</summary>
    private Station Arrived()
    {
        var station = _world.AddStation();
        station.Step(_world, Station.Arrives, new Random(1));
        return station;
    }

    [Fact]
    public void It_is_equally_far_from_both_bases()
    {
        foreach (var size in Enum.GetValues<WorldSize>())
        {
            var (width, height) = WorldSizes.Of(size);
            var world = new World(width, height);
            var station = world.AddStation();
            Assert.Equal(world.Room(world.Bases[0], station.X, station.Y), world.Room(world.Bases[1], station.X, station.Y), 6);
            Assert.True(world.Room(world.Bases[0], station.X, station.Y) > 900);
        }
    }

    [Fact]
    public void Nothing_can_hurt_it_before_it_has_arrived()
    {
        var station = _world.AddStation();
        station.TakeDamage(100, _ship);
        Assert.Equal((900, 1500, false), (station.Shield, station.Health, station.Angry));
        Run(Station.Arrives - 1);
        Assert.False(station.Solid);
        Assert.Empty(station.Stingers);
        Run(1.1);
        Assert.True(station.Solid);
    }

    [Fact]
    public void Shots_take_the_shield_first_and_then_the_health()
    {
        var station = Arrived();
        _ship.Input = new ShipInput(false, false, false, Fire: true);
        Run(1);
        Assert.InRange(station.Shield, 850, 880);
        Assert.Equal(1500, station.Health);
        station.TakeDamage(station.Shield + 40, _ship);
        Assert.Equal((0, 1460, Station.Hull), (station.Shield, station.Health, station.Radius));
    }

    [Fact]
    public void The_shield_grows_back_when_it_is_left_alone_but_the_health_does_not()
    {
        var station = Arrived();
        station.TakeDamage(1000);
        Run(9);
        Assert.Equal((0, 1400), (station.Shield, station.Health));
        Run(3);
        Assert.InRange(station.Shield, 100, 130);
        Run(20);
        Assert.Equal((900, 1400), (station.Shield, station.Health));
    }

    [Fact]
    public void It_leaves_ships_alone_that_do_not_hurt_it()
    {
        Arrived();
        Run(15);
        Assert.Empty(_world.Shots);
        Assert.Equal(_ship.MaxHealth, _ship.Health);
    }

    [Fact]
    public void It_answers_whoever_hurts_it_and_only_that_ship_and_then_calms_down()
    {
        var station = Arrived();
        (_other.X, _other.Y) = (1900, 200);
        Run(2);
        station.TakeDamage(10, _ship);
        Assert.True(station.IsAngryAt(_ship));
        Assert.False(station.IsAngryAt(_other));
        Run(4);
        Assert.True(_ship.Health < _ship.MaxHealth || !_ship.Alive);
        Assert.Equal(_other.MaxHealth, _other.Health);
        Run(5);
        Assert.False(station.Angry);
    }

    [Fact]
    public void It_forgets_a_ship_that_was_destroyed()
    {
        var station = Arrived();
        station.TakeDamage(10, _ship);
        _ship.TakeDamage(1000);
        Run(0.1);
        Assert.False(station.Angry);
    }

    [Theory]
    [InlineData(Difficulty.Easy, 2)]
    [InlineData(Difficulty.Hard, 3)]
    public void Stingers_launch_when_it_arrives_and_stay_close(Difficulty difficulty, int count)
    {
        _world.SetDifficulty(difficulty);
        var station = Arrived();
        Run(3);
        Assert.Equal(count, station.Stingers.Count);
        for (var i = 0; i < 600; i++)
        {
            _world.Step(Tick);
            Assert.All(station.Stingers, s => Assert.True(_world.Room(s, station.X, station.Y) < 330));
        }
        Assert.All(station.Stingers, s => Assert.True(_world.Room(s, station.X, station.Y) > 130));
    }

    [Fact]
    public void Destroying_a_stinger_pays_a_little_makes_the_station_angry_and_a_new_one_comes()
    {
        var station = Arrived();
        Run(3);
        station.Stingers[0].TakeDamage(100, _ship);
        Assert.True(station.IsAngryAt(_ship));
        Run(0.1);
        Assert.Equal(2, station.Stingers.Count);
        Assert.Equal((Stinger.Score, Stinger.Experience), (_ship.Score, _ship.Experience));
        Assert.Equal(Stinger.Coins, Assert.Single(_world.Pickups).Value);
        (_ship.X, _ship.Y) = (100, 900);
        Run(14);
        Assert.Equal(2, station.Stingers.Count);
        Run(2);
        Assert.Equal(3, station.Stingers.Count);
    }

    [Fact]
    public void Destroying_it_leaves_good_loot_and_teaches_everyone_who_helped()
    {
        var station = Arrived();
        station.TakeDamage(500, _other);
        station.TakeDamage(5000, _ship);
        Run(0.05);
        Assert.Null(_world.Station);
        Assert.Equal((400, 200), (_ship.Score, _ship.Experience));
        Assert.Equal((0, 200), (_other.Score, _other.Experience));
        Assert.Equal(80, _world.Pickups.Where(p => p.Kind == PickupKind.Coin).Sum(p => p.Value));
        var loot = _world.Pickups.Where(p => p.Kind != PickupKind.Coin).ToList();
        Assert.Equal((2, 3), (loot.Count(p => p.Level == DropLevel.Rare), loot.Count(p => p.Level == DropLevel.Good)));
    }

    [Fact]
    public void Ships_and_rocks_bounce_off_it()
    {
        var station = Arrived();
        (_ship.Y, _ship.VelocityY) = (250, -300);
        var rock = new Rock(1, 1, 1900, 0, -200, 0);
        _world.AddRock(rock);
        for (var i = 0; i < 180; i++)
        {
            _world.Step(Tick);
            Assert.True(_world.Room(_ship, station.X, station.Y) >= Station.ShieldRadius - 0.01);
            Assert.True(_world.Room(rock, station.X, station.Y) >= Station.ShieldRadius - 0.01);
        }
        Assert.Equal(_ship.MaxHealth, _ship.Health);
        Assert.True(rock.VelocityX > 0);
        Assert.Equal(station.MaxShield, station.Shield);
    }

    [Fact]
    public void Beams_and_thrown_rocks_hurt_it()
    {
        var station = Arrived();
        _ship.AddAmmunition(Weapon.LongLaser);
        _ship.SelectWeapon(Weapon.LongLaser);
        _ship.Input = new ShipInput(false, false, false, Fire: true);
        while (_world.Beams.Count == 0) _world.Step(Tick);
        _ship.Input = default;
        Assert.Equal(860, station.Shield, 6);

        var rock = new Rock(1, 2, 1600, 220, 0, 0);
        rock.Throw(_ship, 0, -500);
        _world.AddRock(rock);
        Run(0.5);
        Assert.Equal(860 - rock.ThrownDamage, station.Shield, 6);
    }

    [Fact]
    public void In_a_match_it_comes_by_the_clock_and_comes_back_after_a_while()
    {
        var world = new World(3200, 1800, new Random(1), new MatchRules { Opening = 1, Station = 40, StationAgain = 35, Length = 1000 });
        var ship = world.AddShip(0)!;
        world.AddShip(1);
        void Pass(double seconds) { for (var i = 0; i < Math.Round(seconds / Tick); i++) world.Step(Tick); }

        Pass(10.5);
        Assert.Null(world.Station);
        Pass(1);
        Assert.InRange(world.Station!.ArrivesIn, 29, 30);
        Pass(30);
        world.Station.TakeDamage(5000, ship);
        Pass(4.5);
        Assert.Null(world.Station);
        Pass(1);
        Assert.NotNull(world.Station);
    }
}
