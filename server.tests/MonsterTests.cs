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

    [Fact]
    public void Moths_chase_a_ship_that_thrusts_and_forget_one_that_does_not()
    {
        var moth = _world.AddMonster(MonsterKind.Moth, 1600, 600, _random);
        Run(4);
        Assert.Equal(100, _ship.Health);

        (_ship.X, _ship.Y) = (moth.X, WrapMath.Wrap(moth.Y - 200, 1800));
        _ship.Input = new ShipInput(false, false, Thrust: true, false);
        for (var i = 0; i < 300 && _ship.Health >= 100; i++)
        {
            (_ship.VelocityX, _ship.VelocityY) = (0, 0);
            _world.Step(Tick);
        }
        Assert.Equal(94, _ship.Health, 6); // Easy is 60 percent of 10.
    }

    [Fact]
    public void A_ray_swallows_old_coins_and_gives_them_back()
    {
        var ray = _world.AddMonster(MonsterKind.Ray, 1600, 1300, _random);
        var coin = new Pickup(900, PickupKind.Coin, 25, 1700, 1300, 0, 0);
        _world.AddPickup(coin);
        Run(6.5);
        Assert.False(coin.Taken); // Ships get the first chance.
        Run(13);
        Assert.True(coin.Taken);
        _world.Pickups.ToList().ForEach(p => p.Taken = true);
        ray.TakeDamage(1000, _ship);
        Run(0.05);
        Assert.Equal(50, _world.Pickups.Sum(p => p.Value));
        Assert.Equal((150, 80), (_ship.Score, _ship.Experience));
    }

    [Fact]
    public void A_ray_flees_when_it_is_hit_and_its_trail_burns()
    {
        var ray = _world.AddMonster(MonsterKind.Ray, 1600, 700, _random);
        Run(1);
        Assert.Empty(ray.Trail);
        ray.TakeDamage(10, _ship);
        Run(1);
        Assert.NotEmpty(ray.Trail);
        (_ship.X, _ship.Y, _ship.VelocityX, _ship.VelocityY) = (ray.Trail[^1].X, ray.Trail[^1].Y, 0, 0);
        Run(0.1);
        Assert.Equal(100 - 8 * 0.6, _ship.Health, 6);
    }

    [Fact]
    public void The_kraken_sleeps_first_and_then_strikes_where_a_ship_was()
    {
        var kraken = _world.AddMonster(MonsterKind.Kraken, 1600, 600, _random);
        _world.AddShipInSpace(1); // With only one team it would go for their base.
        kraken.TakeDamage(500, _ship);
        Assert.Equal(kraken.MaxHealth, kraken.Health);
        Run(StarKraken.Sleeps + 1);
        while (kraken.Strikes.Count == 0) _world.Step(Tick);
        Assert.Equal(100, _ship.Health);
        // One that moves aside in time is safe, and one that stays is hit.
        _ship.X += 200;
        Run(Strike.Warning + 0.1);
        Assert.Equal(100, _ship.Health);
        Run(5);
        Assert.True(_ship.Health < 100);
    }

    [Fact]
    public void The_kraken_heals_when_it_is_left_alone()
    {
        var kraken = _world.AddMonster(MonsterKind.Kraken, 1600, 1100, _random);
        Run(StarKraken.Sleeps + 0.1);
        kraken.TakeDamage(500, _ship);
        Run(9.5);
        Assert.Equal(kraken.MaxHealth - 500, kraken.Health);
        Run(6);
        Assert.Equal(kraken.MaxHealth, kraken.Health);
    }

    [Fact]
    public void The_team_that_beats_the_kraken_gets_coins_and_hits_the_other_base_harder()
    {
        var friend = _world.AddShipInSpace(0);
        var opponent = _world.AddShipInSpace(1);
        var before = (_ship.Coins, friend.Coins, opponent.Coins);
        var kraken = _world.AddMonster(MonsterKind.Kraken, 1600, 1100, _random);
        Run(StarKraken.Sleeps + 0.1);
        kraken.TakeDamage(100, _ship);
        kraken.TakeDamage(5000, null); // A base gun finishes it.
        _world.Step(Tick);
        Assert.Equal((before.Item1 + 50, before.Item2 + 50, before.Item3), (_ship.Coins, friend.Coins, opponent.Coins));
        Assert.Equal(100, _world.Pickups.Where(p => p.Kind == PickupKind.Coin).Sum(p => p.Value));
        var powerUps = _world.Pickups.Where(p => p.Kind != PickupKind.Coin).ToList();
        Assert.Equal((2, 3), (powerUps.Count(p => p.Level == DropLevel.Rare), powerUps.Count(p => p.Level == DropLevel.Good)));
        var home = _world.Bases[1];
        home.Vulnerable = true;
        var shield = home.Shield;
        home.TakeDamage(10, _ship);
        Assert.Equal(shield - 20, home.Shield);
    }

    [Fact]
    public void Monsters_come_at_the_times_in_the_rules()
    {
        var world = new World(3200, 1800, new Random(3), new MatchRules { Opening = 0, Ray = 5, Kraken = 40, KrakenAgain = 80 });
        world.AddShip(0);
        world.AddShip(1);
        void Until(double seconds) { while (world.PhaseLeft > 900 - seconds) world.Step(Tick); }
        while (world.Phase != MatchPhase.Playing) world.Step(Tick);
        Until(4);
        Assert.Empty(world.Monsters);
        Until(6);
        Assert.Single(world.Monsters, m => m.Kind == MonsterKind.Ray);
        Until(11);
        var kraken = Assert.Single(world.Monsters, m => m.Kind == MonsterKind.Kraken);
        Assert.InRange(kraken.WakesIn, 28, 30);
        double Away(HomeBase b) => Math.Abs(WrapMath.Delta(b.X, kraken.X, 3200));
        Assert.Equal(Away(world.Bases[0]), Away(world.Bases[1]), 6);
    }
}
