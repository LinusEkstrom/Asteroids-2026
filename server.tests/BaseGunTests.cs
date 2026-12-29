using Asteroids.Server.Game;
using Xunit.Abstractions;

namespace Asteroids.Server.Tests;

public class BaseGunTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800, rules: new MatchRules { Opening = 0.1, BaseSafe = 0.5, BaseSalesEnd = 60, Length = 100 });
    private readonly Ship _comet;
    private readonly Ship _meteor;
    private readonly HomeBase _target;

    private readonly ITestOutputHelper output;

    public BaseGunTests(ITestOutputHelper output)
    {
        this.output = output;
        _comet = _world.AddShip(0)!;
        _meteor = _world.AddShip(1)!;
        _target = _world.Bases[1]; // At (2400, 900).
        Run(1);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    private void PutComet(double fromBase)
    {
        (_comet.X, _comet.Y, _comet.Angle) = (2400, 900 + fromBase, -Math.PI / 2);
        _world.Step(Tick);
    }

    [Fact]
    public void It_fires_at_opponents_who_come_close()
    {
        PutComet(650);
        Run(3);
        Assert.Empty(_world.Shots);
        Assert.Equal(100, _comet.Health);

        PutComet(500);
        Run(3);
        Assert.InRange(_comet.Health, 60, 90);
        Assert.Equal(0, _meteor.Score); // Nobody gets points for what a gun does.
    }

    [Fact]
    public void Whoever_attacks_from_far_away_is_fired_at_too()
    {
        PutComet(850);
        _comet.Input = new ShipInput(false, false, false, Fire: true);
        Run(3);
        Assert.True(_target.Shield < HomeBase.FirstShield);
        Assert.True(_comet.Health < 100);
    }

    [Fact]
    public void It_leaves_its_own_team_and_protected_ships_alone()
    {
        (_meteor.X, _meteor.Y) = (2400, 1300);
        Run(3);
        Assert.Equal(100, _meteor.Health);
        Assert.Empty(_world.Shots);

        PutComet(500);
        _comet.TakeDamage(1000);
        Run(Ship.RespawnSeconds + 0.1);
        PutComet(500);
        Assert.False(_comet.Solid);
        Run(1);
        Assert.Empty(_world.Shots);
    }

    [Fact]
    public void Better_guns_are_bought_one_step_at_a_time_until_the_best()
    {
        _meteor.Coins = 700;
        foreach (var (level, coins) in new[] { (2, 600), (3, 400), (4, 100) })
        {
            Assert.True(_world.Buy(_meteor, ShopItem.BaseGun));
            Assert.Equal((level, coins), (_target.Gun.Level, _meteor.Coins));
        }
        _meteor.Coins = 1000;
        Assert.False(_world.Buy(_meteor, ShopItem.BaseGun));
        Assert.Equal((1000, 1), (_meteor.Coins, _world.Bases[0].Gun.Level));

        PutComet(700);
        Run(1.5); // The laser hits at once, and only at this distance.
        Assert.Equal(70, _comet.Health);
        Assert.All(_world.Beams, beam => Assert.Equal(_target.Color, beam.Color));
        _target.Reset();
        Assert.Equal(1, _target.Gun.Level);
    }

    [Fact]
    public void It_costs_what_the_next_step_costs()
    {
        _meteor.Coins = 99;
        Assert.False(_world.Buy(_meteor, ShopItem.BaseGun));
        _meteor.Coins = 250;
        Assert.True(_world.Buy(_meteor, ShopItem.BaseGun));
        Assert.False(_world.Buy(_meteor, ShopItem.BaseGun));
        Assert.Equal(150, _meteor.Coins);
    }

    [Fact]
    public void The_base_of_an_empty_team_does_not_fire()
    {
        _world.RemoveShip(_meteor);
        PutComet(500);
        Run(3);
        Assert.Equal(100, _comet.Health);
    }

    /// <summary>Flies back and forth past a base for a minute, and returns the share of its shots that hit.</summary>
    private static double HitRate(Difficulty difficulty, int level, double speed)
    {
        var world = new World(3200, 1800, new Random(5), new MatchRules { Opening = 0, BaseSafe = 0 });
        var ship = world.AddShip(0)!;
        world.AddShip(1);
        world.SetDifficulty(difficulty);
        for (var i = 1; i < level; i++) world.Bases[1].Gun.Upgrade();
        var (fired, hit, x, way) = (0, 0, 2400.0, 1);
        for (var i = 0; i < 60 / Tick; i++)
        {
            x += way * speed * Tick;
            if (Math.Abs(x - 2400) > 300) way = -way;
            (ship.X, ship.Y, ship.VelocityX, ship.VelocityY, ship.InBase) = (x, 1300, way * speed, 0, false);
            world.Step(Tick);
            foreach (var shot in world.Shots) if (shot.Owner is null && shot.Age == 0) fired++;
            foreach (var beam in world.Beams) if (beam.Age == 0) fired++;
            if (ship.Health < ship.MaxHealth) hit++;
            ship.Heal(1000);
        }
        return (double)hit / fired;
    }

    [Fact]
    public void Guns_are_better_on_harder_levels_and_can_be_dodged_on_easy()
    {
        foreach (var level in new[] { 1, 3, 4 })
        {
            var rates = Enum.GetValues<Difficulty>().Select(d => (Moving: HitRate(d, level, 250), Still: HitRate(d, level, 0))).ToList();
            output.WriteLine($"near gun {level}: {string.Join(", ", rates.Select(r => $"{r.Moving:0.00} moving {r.Still:0.00} still"))}");
            Assert.True(rates[0].Still < rates[2].Still);
            Assert.True(rates[0].Moving < rates[2].Moving);
            Assert.True(rates[0].Moving < 0.35);
        }
    }
}
