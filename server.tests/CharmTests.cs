using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class CharmTests
{
    private const double Tick = 1.0 / 60;
    private readonly Random _random = new(1);
    private readonly World _world;
    private readonly Ship _wilma;
    private readonly Ship _friend;
    private readonly Ship _opponent;

    public CharmTests()
    {
        _world = new World(4800, 2700, _random);
        _wilma = _world.AddShipInSpace(0);
        _friend = _world.AddShipInSpace(0);
        _opponent = _world.AddShipInSpace(1);
        _wilma.Hero = Hero.Wilma;
        _wilma.Learn(HeroLevels.Needs[HeroLevels.BigSkill - 1]);
        (_wilma.X, _wilma.Y, _wilma.Angle) = (2400, 500, 0);
        (_friend.X, _friend.Y) = (2400, 2300);
        (_opponent.X, _opponent.Y) = (2400, 1800);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    private Monster Add(MonsterKind kind, double x, double y) => _world.AddMonster(kind, x, y, _random);

    [Fact]
    public void A_whistle_freezes_monsters_and_slows_opponents()
    {
        Assert.False(_world.UseSkill(_wilma)); // Nobody hears it, so it isn't wasted.
        var worm = Add(MonsterKind.Worm, 2650, 500);
        (_opponent.X, _opponent.Y, _opponent.Angle, _opponent.Input) = (2400, 700, Math.PI / 2, new ShipInput(false, false, true));
        Assert.True(_world.UseSkill(_wilma));
        var x = worm.X;
        Run(1.9);
        Assert.Equal(x, worm.X);
        Assert.InRange(_opponent.VelocityY, 100, Ship.MaxSpeed * HeroClass.WhistleSpeed + 0.01);
        Run(1.5);
        Assert.NotEqual(x, worm.X);
        Assert.InRange(_opponent.VelocityY, Ship.MaxSpeed * HeroClass.WhistleSpeed + 1, Ship.MaxSpeed + 0.01);
    }

    [Theory]
    [InlineData(MonsterKind.Worm)]
    [InlineData(MonsterKind.Moth)]
    public void A_charmed_monster_bites_opponents_but_not_her_team_and_is_wild_again_later(MonsterKind kind)
    {
        for (var i = 0; i < 4; i++) Add(kind, 2700, 500 + i * 30);
        Assert.True(_world.UseBigSkill(_wilma));
        Assert.Equal(kind == MonsterKind.Moth ? 4 : 1, _world.Monsters.Count(m => m.Friend == _wilma));
        foreach (var wild in _world.Monsters.Where(m => m.Friend is null)) wild.Freeze(100);
        (_friend.X, _friend.Y) = (2300, 500);
        (_opponent.X, _opponent.Y) = (2600, 900);
        var health = _opponent.Health;
        Run(8);
        Assert.True(_opponent.Health < health || !_opponent.Alive);
        Assert.True(_wilma.DamageDone > 0);
        Assert.Equal((_wilma.MaxHealth, _friend.MaxHealth), (_wilma.Health, _friend.Health));
        Run(12.1);
        Assert.All(_world.Monsters, m => Assert.Null(m.Friend));
    }

    [Fact]
    public void It_follows_her_and_spares_her_after_the_farewell()
    {
        var worm = Add(MonsterKind.Worm, 2600, 500);
        _world.UseBigSkill(_wilma);
        for (var i = 0; i < 15 * 60; i++)
        {
            _wilma.X = WrapMath.Wrap(_wilma.X + 300 * Tick, 4800);
            _world.Step(Tick);
        }
        Assert.InRange(_world.Room(_wilma, worm.X, worm.Y), 0, 450);
        Run(9.8); // Until just before the 5 seconds have passed.
        Assert.Null(worm.Friend);
        Assert.Equal(_wilma.MaxHealth, _wilma.Health);
        (_wilma.X, _wilma.Y) = (worm.X + 150, worm.Y);
        Run(6);
        Assert.True(_wilma.Health < _wilma.MaxHealth);
    }

    [Fact]
    public void Shots_and_lasers_of_her_team_pass_through_it_but_not_those_of_others()
    {
        var ray = Add(MonsterKind.Ray, 2600, 500);
        _world.UseBigSkill(_wilma);
        ray.Freeze(10);
        _wilma.AddAmmunition(Weapon.LongLaser);
        _wilma.SelectWeapon(Weapon.LongLaser);
        _wilma.Input = new ShipInput(false, false, false, Fire: true);
        Run(2);
        Assert.Equal(ray.MaxHealth, ray.Health);
        (_opponent.X, _opponent.Y, _opponent.Angle, _opponent.Input) = (2850, 500, Math.PI, new ShipInput(false, false, false, Fire: true));
        Run(1);
        Assert.True(ray.Health < ray.MaxHealth);
    }

    [Fact]
    public void A_charmed_ray_brings_her_coins()
    {
        Add(MonsterKind.Ray, 2600, 500);
        _world.UseBigSkill(_wilma);
        _friend.Coins = 100;
        (_friend.X, _friend.Y) = (2700, 800);
        _friend.TakeDamage(1000);
        var before = _wilma.Coins;
        Run(8);
        Assert.Equal(before + 50, _wilma.Coins);
    }

    [Fact]
    public void Without_a_monster_near_three_moths_come_and_the_kraken_never_does()
    {
        Add(MonsterKind.Kraken, 2700, 500);
        Assert.True(_world.UseBigSkill(_wilma));
        Assert.Equal(3, _world.Monsters.Count(m => m is GlowMoth && m.Friend == _wilma));
        Assert.Null(_world.Monsters[0].Friend);
        _wilma.TakeDamage(1000);
        Run(0.1);
        Assert.All(_world.Monsters, m => Assert.Null(m.Friend));
    }

    [Fact]
    public void Rocks_that_a_charmed_worm_eats_count_as_hers()
    {
        Add(MonsterKind.Worm, 2600, 500);
        _world.UseBigSkill(_wilma);
        var rock = new Rock(1, 1, 2550, 700, 0, 0);
        _world.AddRock(rock);
        Run(6);
        Assert.True(rock.Eaten);
        Assert.True(_wilma.Score > 0);
    }

    [Fact]
    public void A_computer_whistles_and_makes_friends()
    {
        var world = new World(4800, 2700, _random);
        world.SetDifficulty(Difficulty.Hard);
        world.AddShip(0);
        world.SetComputers(1, 1);
        var pilot = world.Ships.Single(world.IsComputer);
        pilot.Hero = Hero.Wilma;
        pilot.Learn(500);
        (pilot.X, pilot.Y, pilot.InBase) = (2400, 500, false);
        world.AddMonster(MonsterKind.Worm, 2700, 500, _random);
        var friends = false;
        for (var i = 0; i < 20 * 60; i++)
        {
            world.Step(Tick);
            friends |= world.Monsters.Any(m => m.Friend == pilot);
        }
        Assert.True(friends);
    }
}
