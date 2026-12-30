using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class DroneTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(4800, 2700, rules: new MatchRules { Opening = 0.1, BaseSafe = 0.5, BaseSalesEnd = 200, Length = 400 });
    private readonly Ship _comet;
    private readonly Ship _meteor;
    private readonly HomeBase _home;

    public DroneTests()
    {
        _comet = _world.AddShip(0)!;
        _meteor = _world.AddShip(1)!;
        _comet.Hero = _meteor.Hero = Hero.Bulk;
        _home = _world.Bases[1];
        Run(1);
        // Far from everything until a test moves it.
        PutComet(1300);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    private void PutComet(double fromBase) => (_comet.X, _comet.Y, _comet.VelocityX, _comet.VelocityY, _comet.Angle) = (_home.X, _home.Y + fromBase, 0, 0, -Math.PI / 2);

    private void BuySystem()
    {
        _meteor.Coins = BaseDrones.SystemPrice;
        Assert.True(_world.Buy(_meteor, ShopItem.Drones));
        Assert.Equal(0, _meteor.Coins);
    }

    [Fact]
    public void The_system_comes_with_five_drones_that_are_launched_every_ten_seconds()
    {
        _meteor.Coins = BaseDrones.SystemPrice - 1;
        Assert.False(_world.Buy(_meteor, ShopItem.Drones));
        BuySystem();
        for (var flying = 1; flying <= 5; flying++)
        {
            Run(1);
            Assert.Equal((flying, 5 - flying), (_home.Drones.Flying.Count, _home.Drones.Waiting));
            Run(8.9);
            Assert.Equal(flying, _home.Drones.Flying.Count);
            Run(0.1);
        }
        Run(20);
        Assert.Equal(5, _home.Drones.Flying.Count);
        Assert.All(_home.Drones.Flying, d => Assert.InRange(_world.Room(d, _home.X, _home.Y), 130, 330));
        Assert.Empty(_world.Bases[0].Drones.Flying);
        _meteor.Coins = 1000;
        Assert.False(_world.Buy(_meteor, ShopItem.Drones)); // There is no room for more.
    }

    [Fact]
    public void Lost_drones_cost_less_than_the_system_and_come_one_at_a_time()
    {
        BuySystem();
        Run(55); // Long enough after the last launch for the next one to come at once.
        foreach (var drone in _home.Drones.Flying.Take(3)) drone.TakeDamage(100, _comet);
        Run(0.1);
        Assert.Equal(3, _home.Drones.Missing);
        _meteor.Coins = 14;
        Assert.False(_world.Buy(_meteor, ShopItem.Drones));
        _meteor.Coins = 35; // Enough for two of the three.
        Assert.True(_world.Buy(_meteor, ShopItem.Drones));
        Assert.Equal((5, 1), (_meteor.Coins, _home.Drones.Missing));
        Run(1);
        Assert.Equal(3, _home.Drones.Flying.Count);
        Run(10);
        Assert.Equal(4, _home.Drones.Flying.Count);
        Assert.True(BaseDrones.Most * BaseDrones.Price < BaseDrones.SystemPrice);
    }

    [Fact]
    public void They_attack_opponents_near_the_base_and_leave_everyone_else_alone()
    {
        BuySystem();
        (_meteor.X, _meteor.Y) = (_home.X + 300, _home.Y);
        Run(25);
        Assert.Empty(_world.Shots);

        PutComet(660); // Out of reach for the basic gun.
        Run(6);
        Assert.True(_comet.Health < _comet.MaxHealth || !_comet.Alive);
        Assert.Equal(_meteor.MaxHealth, _meteor.Health);
        Assert.Equal((HomeBase.MaxHealth, HomeBase.MaxShield), (_home.Health, _home.Shield)); // Their shots pass over it.
        Assert.All(_home.Drones.Flying, d => Assert.True(_world.Room(d, _home.X, _home.Y) < 900));
    }

    [Fact]
    public void They_answer_an_opponent_who_shoots_one_of_them_from_far_away()
    {
        BuySystem();
        Run(12);
        PutComet(850);
        Run(2);
        Assert.Empty(_world.Shots);
        _home.Drones.Flying[0].TakeDamage(5, _comet);
        Run(4);
        Assert.True(_comet.Health < _comet.MaxHealth);
    }

    [Fact]
    public void Shots_of_the_own_team_pass_through_and_those_of_opponents_destroy_them_for_points_and_coins()
    {
        BuySystem();
        Run(1);
        var drone = _home.Drones.Flying[0];
        Assert.True(new Shot(_meteor, drone.X, drone.Y, 0, 0).Step(Tick, [drone], _world.Width, _world.Height));
        for (var i = 0; i < 3; i++) Assert.False(new Shot(_comet, drone.X, drone.Y, 0, 0).Step(Tick, [drone], _world.Width, _world.Height));
        Assert.False(drone.Alive);
        Run(0.1);
        Assert.Empty(_home.Drones.Flying);
        Assert.Equal((Fighter.Score, Fighter.Experience), (_comet.Score, _comet.Experience));
        Assert.Equal(Fighter.Coins, Assert.Single(_world.Pickups).Value);
    }

    [Fact]
    public void They_shoot_rocks_that_are_about_to_hit_the_base_but_not_those_that_pass()
    {
        BuySystem();
        Run(25);
        // Out of the base gun's reach, so only the drones can hit it.
        _world.AddRock(new Rock(1, 1, _home.X + 690, _home.Y, 0, 60));
        Run(1);
        Assert.Empty(_world.Shots);
        _world.AddRock(new Rock(2, 1, _home.X - 690, _home.Y, 110, 0));
        var shot = false;
        for (var i = 0; i < 90 && !shot; i++)
        {
            _world.Step(Tick);
            shot = _world.Shots.Any(s => _home.Drones.Flying.Any(d => _world.Room(d, s.X, s.Y) < 30));
        }
        Assert.True(shot);
    }

    [Fact]
    public void The_system_is_gone_with_the_base_and_in_the_next_match()
    {
        BuySystem();
        Run(12);
        _home.TakeDamage(1e6, _comet);
        _world.Step(Tick);
        Assert.Equal(MatchPhase.Results, _world.Phase);
        Assert.Empty(_home.Drones.Flying);
        Assert.False(_home.Drones.Installed);
    }

    [Fact]
    public void They_can_not_be_bought_when_things_for_bases_are_not_for_sale()
    {
        Run(200);
        _meteor.Coins = 1000;
        Assert.False(_world.Buy(_meteor, ShopItem.Drones));
    }
}
