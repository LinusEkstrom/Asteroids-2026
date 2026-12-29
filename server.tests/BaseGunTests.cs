using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class BaseGunTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800, rules: new MatchRules { Opening = 0.1, BaseSafe = 0.5, BaseSalesEnd = 60, Length = 100 });
    private readonly Ship _comet;
    private readonly Ship _meteor;
    private readonly HomeBase _target;

    public BaseGunTests()
    {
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
        Run(0.9); // The laser hits at once, and only at this distance.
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
}
