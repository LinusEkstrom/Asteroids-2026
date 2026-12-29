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
        Run(kind == MonsterKind.Moth ? 21.9 : 11.9);
        Assert.Contains(_world.Monsters, m => m.Friend == _wilma);
        Run(0.2);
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

    [Theory]
    [InlineData(MonsterKind.Moth, 1)]
    [InlineData(MonsterKind.Ray, 2)]
    [InlineData(MonsterKind.Worm, 3)]
    [InlineData(MonsterKind.Kraken, 5)]
    public void Each_kind_has_a_level(MonsterKind kind, int level) => Assert.Equal(level, Add(kind, 2600, 500).Level);

    [Fact]
    public void Skills_last_longer_on_weak_monsters_and_at_high_hero_levels()
    {
        foreach (var seconds in new Func<int, int, double>[] { Taming.FreezeSeconds, Taming.CharmSeconds })
            for (var hero = 1; hero <= HeroLevels.Needs.Count; hero++)
                for (var monster = 1; monster <= 5; monster++)
                {
                    if (hero > 1) Assert.True(seconds(hero, monster) >= seconds(hero - 1, monster));
                    if (monster > 1) Assert.True(seconds(hero, monster) <= seconds(hero, monster - 1));
                }
        var worm = Add(MonsterKind.Worm, 2600, 500);
        _wilma.Learn(HeroLevels.Needs[^1]);
        _world.UseBigSkill(_wilma);
        Assert.Equal(35, worm.CharmedFor);
    }

    [Fact]
    public void A_worm_that_has_eaten_a_lot_is_a_level_stronger()
    {
        var worm = Add(MonsterKind.Worm, 2600, 1300);
        for (var i = 0; i < 6; i++) _world.AddRock(new Rock(i + 1, 2, 2600 + 60 * i, 1300, 0, 0));
        Run(15);
        Assert.InRange(worm.Parts.Count, Worm.LongLength, Worm.MostLength);
        Assert.Equal(4, worm.Level);
    }

    [Fact]
    public void A_kraken_resists_a_beginner_and_the_whistle_is_not_wasted()
    {
        var kraken = Add(MonsterKind.Kraken, 2650, 500);
        (_wilma.X, _wilma.Y) = (2400, 2300);
        Run(StarKraken.Sleeps + 0.1);
        (_wilma.X, _wilma.Y) = (2400, 500);
        var beginner = _friend;
        (beginner.Hero, beginner.X, beginner.Y) = (Hero.Wilma, 2400, 450);
        Assert.False(_world.UseSkill(beginner));
        Assert.Equal((0, 0), (beginner.SkillReadyIn, kraken.FrozenFor));
        Assert.True(kraken.ResistedFor > 0);
        Assert.True(_world.UseSkill(_wilma));
        Assert.Equal(0.3, kraken.FrozenFor);
        Run(1.6);
        Assert.Equal(0, kraken.ResistedFor);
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
