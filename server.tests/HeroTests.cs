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
        Assert.False(world.SetHero(ship, (Hero)4));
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
        Assert.InRange(_own.VelocityX, 0, Ship.MaxSpeed + 1);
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
    public void Magda_pulls_in_coins()
    {
        _own.Hero = Hero.Magda;
        Assert.False(_world.UseSkill(_own));
        _opponent.Coins = 100;
        _opponent.TakeDamage(1000);
        _world.Step(Tick);
        Assert.NotEmpty(_world.Pickups);
        Assert.True(_world.UseSkill(_own));
        Run(1);
        Assert.Empty(_world.Pickups);
        Assert.Equal(50, _own.Coins);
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
}
