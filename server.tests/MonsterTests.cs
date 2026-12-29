using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class MonsterTests
{
    private const double Tick = 1.0 / 60;
    private readonly Random _random = new(1);
    private readonly World _world;
    private readonly Ship _ship;

    public MonsterTests()
    {
        _world = new World(3200, 1800, _random);
        _ship = _world.AddShipInSpace(0);
        (_ship.X, _ship.Y, _ship.Angle) = (1600, 300, 0);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    private Worm AddWorm(double x, double y) => (Worm)_world.AddMonster(MonsterKind.Worm, x, y, _random);

    [Fact]
    public void A_worm_comes_out_of_the_rock_it_hides_in()
    {
        var rock = new Rock(1, 0, 1600, 1400, 0, 0) { Hides = MonsterKind.Worm };
        _world.AddRock(rock);
        Run(0.1);
        Assert.Empty(_world.Monsters);
        rock.TakeDamage(1000, _ship);
        Run(0.1);
        Assert.Equal(MonsterKind.Worm, Assert.Single(_world.Monsters).Kind);
    }

    [Theory]
    [InlineData(Difficulty.Easy, 12)]
    [InlineData(Difficulty.Hard, 20)]
    public void A_worm_hunts_and_bites_a_ship_and_harder_ones_bite_harder(Difficulty difficulty, double bite)
    {
        _world.SetDifficulty(difficulty);
        AddWorm(1850, 300);
        for (var i = 0; i < 600 && _ship.Health >= 100; i++) _world.Step(Tick);
        Assert.Equal(100 - bite, _ship.Health, 6);
        Run(0.5);
        Assert.Equal(100 - bite, _ship.Health, 6); // Not again at once.
    }

    [Fact]
    public void A_worm_leaves_ships_in_their_base_alone_and_never_enters_it()
    {
        var home = _world.Bases[0];
        (_ship.X, _ship.Y) = (home.X, home.Y);
        _ship.InBase = true;
        var worm = AddWorm(home.X + 260, home.Y);
        for (var i = 0; i < 1200; i++)
        {
            _world.Step(Tick);
            Assert.True(Math.Abs(WrapMath.Delta(home.X, worm.X, 3200)) + Math.Abs(WrapMath.Delta(home.Y, worm.Y, 1800)) > HomeBase.Size);
        }
        Assert.Equal(100, _ship.Health);
    }

    [Fact]
    public void A_worm_eats_small_rocks_and_grows()
    {
        (_ship.X, _ship.Y) = (200, 900);
        var worm = AddWorm(1600, 300);
        var health = worm.MaxHealth;
        var rock = new Rock(1, 1, 1750, 300, 0, 0);
        _world.AddRock(rock);
        Run(6);
        Assert.Equal((8, health + 25), (worm.Parts.Count, worm.MaxHealth));
        Assert.True(rock.Eaten);
        Assert.DoesNotContain(rock, _world.Rocks);
        Assert.Equal(0, _ship.Score);
    }

    [Fact]
    public void Destroying_a_monster_gives_points_experience_coins_and_a_power_up()
    {
        var worm = AddWorm(1600, 1300);
        worm.TakeDamage(1000, _ship);
        Run(0.05);
        Assert.Empty(_world.Monsters);
        Assert.Equal((200, 100), (_ship.Score, _ship.Experience));
        Assert.Equal(50, _world.Pickups.Where(p => p.Kind == PickupKind.Coin).Sum(p => p.Value));
        Assert.Single(_world.Pickups, p => p.Kind != PickupKind.Coin);
    }

    [Fact]
    public void Shots_hit_any_part_of_a_worm_and_a_beam_hurts_it_once()
    {
        var worm = AddWorm(1750, 300);
        var health = worm.Health;
        _ship.Input = new ShipInput(false, false, false, Fire: true);
        Run(0.3);
        _ship.Input = default;
        Run(0.3);
        Assert.True(worm.Health < health);

        health = worm.Health;
        for (var i = 0; i < worm.Parts.Count; i++) (worm.Parts[i].X, worm.Parts[i].Y) = (_ship.X + 60 + i * 20, _ship.Y);
        _ship.AddAmmunition(Weapon.ShortLaser);
        _ship.SelectWeapon(Weapon.ShortLaser);
        _ship.Input = new ShipInput(false, false, false, Fire: true);
        while (_world.Beams.Count == 0) _world.Step(Tick);
        Assert.Equal(health - 20, worm.Health, 6);
    }

    [Fact]
    public void Worms_hide_in_rocks_from_the_second_wave()
    {
        var world = new World(3200, 1800, new Random(2));
        world.AddShip(0);
        while (world.Wave < 1) world.Step(Tick);
        Assert.DoesNotContain(world.Rocks, r => r.Hides is not null);
        while (world.Wave < 2) world.Step(Tick);
        Assert.Contains(world.Rocks, r => r.Hides == MonsterKind.Worm);
    }
}
