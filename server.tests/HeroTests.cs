using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class HeroTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800);
    private readonly Ship _own;
    private readonly Ship _friend;
    private readonly Ship _opponent;

    public HeroTests()
    {
        _own = _world.AddShipInSpace(0);
        _friend = _world.AddShipInSpace(0);
        _opponent = _world.AddShipInSpace(1);
        (_own.X, _own.Y, _own.Angle) = (1300, 300, 0);
        (_friend.X, _friend.Y) = (1300, 600);
        (_opponent.X, _opponent.Y) = (1700, 300);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    [Fact]
    public void A_team_gets_different_heroes_to_begin_with()
    {
        var world = new World(3200, 1800, new Random(1));
        var ships = Enumerable.Range(0, 4).Select(_ => world.AddShip(0)!).ToList();
        Assert.Equal(4, ships.Select(s => s.Hero).Distinct().Count());
    }

    [Fact]
    public void The_hero_can_change_until_the_ship_leaves_its_base()
    {
        var world = new World(3200, 1800, new Random(1), new MatchRules());
        var ship = world.AddShip(0)!;
        Assert.True(world.SetHero(ship, Hero.Flint));
        Assert.True(world.SetHero(ship, Hero.Bulk));
        Assert.False(world.SetHero(ship, (Hero)5));
        ship.CanPickHero = false;
        Assert.False(world.SetHero(ship, Hero.Flint));
        Assert.Equal(Hero.Bulk, ship.Hero);
        ship.Reset(0);
        Assert.Equal(Hero.Bulk, ship.Hero); // Kept for the next match.
    }

    [Fact]
    public void Vega_dashes_and_then_has_to_wait()
    {
        _own.Hero = Hero.Vega;
        _opponent.Y = 900;
        Assert.True(_world.UseSkill(_own));
        Run(0.5);
        Assert.InRange(_own.VelocityX, 900, HeroClass.DashSpeed);
        Assert.False(_world.UseSkill(_own));
        Run(1.1);
        Assert.InRange(_own.VelocityX, 0, Ship.MaxSpeed * 1.1 + 1);
        Run(6.5);
        Assert.True(_world.UseSkill(_own));
    }

    [Fact]
    public void Bulk_gives_shield_to_his_team_nearby()
    {
        _own.Hero = Hero.Bulk;
        Assert.True(_world.UseSkill(_own));
        Assert.Equal((25, 25, 0), (_own.Shield, _friend.Shield, _opponent.Shield));

        Run(20.1);
        _friend.X = 3000;
        Assert.True(_world.UseSkill(_own));
        Assert.Equal((50, 25), (_own.Shield, _friend.Shield));

        Run(20.1);
        _own.Shield = 100;
        Assert.False(_world.UseSkill(_own)); // Nobody needs it, so it isn't wasted.
        Assert.Equal(0, _own.SkillReadyIn);
    }

    [Fact]
    public void Magda_pulls_in_coins_in_front_of_her()
    {
        _own.Hero = Hero.Magda;
        Assert.False(_world.UseSkill(_own));
        _opponent.Coins = 100;
        _opponent.TakeDamage(1000);
        _world.Step(Tick);
        Assert.NotEmpty(_world.Pickups);
        foreach (var degrees in new[] { 180, 60, -60 })
        {
            _own.Angle = degrees * Math.PI / 180;
            Assert.False(_world.UseSkill(_own)); // They are behind her, or too far to the side.
        }
        _own.Angle = 40 * Math.PI / 180;
        Assert.True(_world.UseSkill(_own));
        Run(1);
        Assert.Empty(_world.Pickups);
        Assert.Equal(60, _own.Coins); // Half of 100, and 20% more for Magda.
    }

    [Fact]
    public void Flint_throws_the_nearest_rock_at_opponents()
    {
        _own.Hero = Hero.Flint;
        Assert.False(_world.UseSkill(_own));
        var rock = new Rock(1, 1, 1150, 300, 0, 0); // Behind him.
        _world.AddRock(rock);
        (_friend.X, _friend.Y) = (1500, 300); // In the way, but it passes through teammates.
        Assert.True(_world.UseSkill(_own));
        Run(0.7);
        Assert.Equal((100, 100, 40), (_own.Health, _friend.Health, _opponent.Health));
        Assert.Equal(60, _own.DamageDone);
        Assert.False(rock.Alive);
    }

    [Fact]
    public void A_thrown_rock_that_misses_slows_down()
    {
        _own.Hero = Hero.Flint;
        _opponent.Y = 900;
        var rock = new Rock(1, 1, 1400, 300, 0, 0);
        _world.AddRock(rock);
        Assert.True(_world.UseSkill(_own));
        Run(2);
        Assert.Null(rock.ThrownBy);
        Assert.True(rock.VelocityX <= rock.Class.MaxSpeed + 0.001);
    }

    [Fact]
    public void Skills_do_not_work_in_a_base()
    {
        _own.InBase = true;
        foreach (var hero in Enum.GetValues<Hero>())
        {
            _own.Hero = hero;
            Assert.False(_world.UseSkill(_own));
        }
    }

    [Fact]
    public void A_computer_takes_over_the_ship_of_a_player_who_leaves_and_the_next_player_gets_it_back()
    {
        var world = new World(3200, 1800, new Random(1), new MatchRules());
        world.SetTeams(2, fillPlaces: true);
        var stays = world.AddShip(0)!;
        var ship = world.AddShip(1)!;
        world.SetHero(ship, Hero.Flint);
        (ship.Name, ship.Coins, ship.Score, ship.X) = ("Bo", 321, 900, 1000);
        ship.AddShip(2);
        ship.SetLevel(2);
        ship.AddAmmunition(Weapon.LongLaser);
        ship.TakeDamage(50);

        world.RemoveShip(ship);
        Assert.Equal(4, world.Ships.Count);
        Assert.Contains(ship, world.Ships);
        Assert.True(world.IsComputer(ship));
        Assert.Equal(("", 321, 2, 150, 1000, Hero.Flint), (ship.Name, ship.Coins, ship.Level, ship.Health, ship.X, ship.Hero));

        Assert.Same(ship, world.AddShip(1));
        Assert.False(world.IsComputer(ship));
        Assert.Equal((321, 2, 150, 10, 0), (ship.Coins, ship.Level, ship.Health, ship.Ammunition[(int)Weapon.LongLaser], ship.Score));
        Assert.True(ship.InBase);

        // Nobody is left to play with.
        world.RemoveShip(ship);
        world.RemoveShip(stays);
        Assert.Empty(world.Ships);
    }

    private void PrepareBig(Hero hero)
    {
        _own.Hero = hero;
        Assert.False(_world.UseBigSkill(_own)); // Not learned yet.
        _own.Learn(400);
    }

    [Fact]
    public void Experience_brings_levels_with_more_health_and_damage()
    {
        _own.TakeDamage(50);
        _own.Learn(99);
        Assert.Equal((1, 100), (_own.HeroLevel, _own.MaxHealth));
        _own.Learn(1);
        Assert.Equal((2, 105, 52.5), (_own.HeroLevel, _own.MaxHealth, _own.Health));
        Assert.Equal(1.05, _own.Power, 6);
        _own.Learn(1300);
        Assert.Equal((5, 110), (_own.HeroLevel, _own.MaxHealth));
        _own.Hero = Hero.Vega;
        Assert.True(_world.UseSkill(_own));
        Assert.Equal(6.4, _own.SkillReadyIn, 6);
        _own.Hero = Hero.Bulk;
        _own.Learn(800);
        Assert.Equal((6, 115), (_own.HeroLevel, _own.MaxHealth));

        _own.TakeDamage(1000);
        Assert.Equal(6, _own.HeroLevel); // Kept when destroyed, but not for the next match.
        _own.Reset(0);
        Assert.Equal((1, 0, 100), (_own.HeroLevel, _own.Experience, _own.Health));
    }

    [Fact]
    public void Destroying_a_ship_teaches_the_whole_team_nearby()
    {
        _opponent.TakeDamage(1000, _own);
        _world.Step(Tick);
        Assert.Equal((100, 50, 0), (_own.Experience, _friend.Experience, _opponent.Experience));
    }

    [Fact]
    public void Nothing_hits_Vega_on_her_ghost_lap_and_she_can_not_fire()
    {
        PrepareBig(Hero.Vega);
        Assert.True(_world.UseBigSkill(_own));
        _own.TakeDamage(50);
        _own.Input = new ShipInput(false, false, false, Fire: true);
        Run(1.5);
        Assert.Equal(_own.MaxHealth, _own.Health);
        Assert.Empty(_world.Shots);
        Run(0.6);
        Assert.NotEmpty(_world.Shots);
        Assert.InRange(_own.BigReadyIn, 42, 44);
    }

    [Fact]
    public void Shots_and_rocks_stop_at_the_umbrella()
    {
        PrepareBig(Hero.Bulk);
        (_friend.X, _friend.Y) = (1400, 300);
        _opponent.Angle = Math.PI;
        _opponent.Input = new ShipInput(false, false, false, Fire: true);
        var rock = new Rock(1, 1, 1300, 600, 0, -200);
        _world.AddRock(rock);
        Assert.True(_world.UseBigSkill(_own));
        Run(3);
        Assert.Equal((_own.MaxHealth, 100), (_own.Health, _friend.Health));
        Assert.True(rock.VelocityY > 0);
        Run(3);
        Assert.True(_friend.Health < 100);
    }

    [Fact]
    public void The_black_hole_gathers_rocks_and_opponents()
    {
        PrepareBig(Hero.Magda);
        (_opponent.X, _opponent.Y) = (1900, 300);
        (_friend.X, _friend.Y) = (1630, 600);
        var rock = new Rock(1, 2, 1630, 0, 0, 0);
        _world.AddRock(rock);
        Assert.True(_world.UseBigSkill(_own));
        Run(1);
        Assert.True(_opponent.VelocityX < -100);
        Assert.True(rock.VelocityY > 50);
        Assert.Equal((0, 0), (_friend.VelocityX, _friend.VelocityY));
        Run(2.1);
        Assert.Empty(_world.Holes);
        Run(0.1);
        Assert.True(Math.Abs(rock.VelocityY) <= rock.Class.MaxSpeed + 1);
    }

    [Fact]
    public void A_rock_shower_hurts_what_is_in_front_and_leaves_nothing()
    {
        PrepareBig(Hero.Flint);
        (_opponent.X, _opponent.Y) = (1450, 300);
        Assert.True(_world.UseBigSkill(_own));
        Assert.Equal(8, _world.Rocks.Count);
        Run(2);
        Assert.True(_opponent.Health <= 75);
        Assert.Equal(100, _friend.Health);
        Assert.All(_world.Rocks, r => Assert.False(r.Alive));
    }

    [Fact]
    public void Vega_is_quick_and_fragile_and_Bulk_is_slow()
    {
        (_own.Hero, _friend.Hero, _opponent.Hero) = (Hero.Vega, Hero.Bulk, Hero.Flint);
        foreach (var ship in new[] { _own, _friend, _opponent }) ship.Input = new ShipInput(false, false, Thrust: true);
        _friend.Angle = _opponent.Angle = 0;
        Run(0.5);
        Assert.Equal(1.15, _own.VelocityX / _opponent.VelocityX, 6);
        Assert.Equal(0.85, _friend.VelocityX / _opponent.VelocityX, 6);
        Assert.Equal((85, 85), (_own.Health, _own.MaxHealth));
        Run(6);
        Assert.InRange(_own.VelocityX, Ship.MaxSpeed + 10, Ship.MaxSpeed * 1.1 + 1);
    }

    [Theory]
    [InlineData(Hero.Vega, false, 1, 1)]
    [InlineData(Hero.Bulk, false, 1, 1)]
    [InlineData(Hero.Bulk, true, 1.5, 1.15)]
    [InlineData(Hero.Magda, true, 1, 0.9)]
    [InlineData(Hero.Flint, false, 1.25, 0.85)]
    public void Each_role_is_good_at_something_else(Hero hero, bool nearHome, double rocks, double opponents)
    {
        (_own.Hero, _own.NearHome) = (hero, nearHome);
        Assert.Equal(rocks, _own.PowerAgainst(new Rock(1, 0, 0, 0, 0, 0)), 6);
        Assert.Equal(opponents, _own.PowerAgainst(_opponent), 6);
        Assert.Equal(opponents, _own.PowerAgainst(_world.Bases[1]), 6);
    }

    [Fact]
    public void Home_is_as_far_as_the_gun_of_the_base_reaches()
    {
        var home = _world.Bases[0];
        (_own.X, _own.Y) = (home.X + 580, home.Y);
        _world.Step(Tick);
        Assert.True(_own.NearHome);
        _own.X += 80;
        _world.Step(Tick);
        Assert.False(_own.NearHome);
    }
}
