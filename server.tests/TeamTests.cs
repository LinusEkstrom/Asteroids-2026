using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class TeamTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800);

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    [Fact]
    public void Players_join_the_smaller_team_unless_they_ask_for_one()
    {
        Assert.Equal(0, _world.AddShip()!.Side);
        Assert.Equal(0, _world.AddShip(0)!.Side);
        Assert.Equal(1, _world.AddShip()!.Side);
        Assert.Equal(1, _world.AddShip(99)!.Side);
    }

    [Theory]
    [InlineData(Weapon.Basic)]
    [InlineData(Weapon.LongLaser)]
    [InlineData(Weapon.ClusterBomb)]
    public void Weapons_do_not_hurt_teammates_but_reach_the_opponent_behind(Weapon weapon)
    {
        var shooter = _world.AddShip(0)!;
        var friend = _world.AddShip(0)!;
        var opponent = _world.AddShip(1)!;
        (shooter.X, shooter.Y) = (1600, 900); // Points up.
        (friend.X, friend.Y) = (1600, 800);
        (opponent.X, opponent.Y) = (1600, 600);
        if (weapon != Weapon.Basic) shooter.AddAmmunition(weapon);
        shooter.SelectWeapon(weapon);
        shooter.Input = new ShipInput(false, false, false, Fire: true);
        shooter.Input = default;
        Run(2);
        Assert.Equal(100, friend.Health);
        Assert.True(opponent.Health < 100);
    }

    [Fact]
    public void Teammates_bounce_without_damage()
    {
        var a = _world.AddShip(0)!;
        var b = _world.AddShip(0)!;
        (a.X, a.Y, a.VelocityX) = (1500, 300, 400);
        (b.X, b.Y, b.VelocityX) = (1600, 300, -400);
        Run(0.5);
        Assert.True(a.VelocityX < 0 && b.VelocityX > 0);
        Assert.Equal((100, 100), (a.Health, b.Health));
    }

    [Fact]
    public void Changing_team_moves_the_ship_but_neither_repairs_it_nor_costs_anything()
    {
        var world = new World(3200, 1800, new Random(1));
        var ship = world.AddShip(0)!;
        var other = world.AddShip(1)!;
        ship.Coins = 80;
        ship.AddShield();
        ship.TakeDamage(80); // 50 goes to the shield.
        ship.AddShield();
        ship.AddAmmunition(Weapon.Heavy);
        ship.ChangeSide(1);
        ship.ChangeSide(7); // Doesn't exist.
        world.Step(Tick);
        Assert.True(ship.Ghost);
        Assert.InRange(ship.X, 1600, 3200);
        for (var i = 0; i < 130; i++) world.Step(Tick);
        Assert.True(ship.Alive && ship.ProtectedFor > 0);
        Assert.Equal((70, 50, 80, 40), (ship.Health, ship.Shield, ship.Coins, ship.Ammunition[(int)Weapon.Heavy]));
        Assert.Equal((1, 0), (ship.Side, other.Score));
        Assert.Empty(world.Pickups);
    }

    [Fact]
    public void A_ship_destroyed_after_changing_team_comes_back_as_good_as_new()
    {
        var ship = _world.AddShip(0)!;
        ship.TakeDamage(60);
        ship.ChangeSide(1);
        Run(6);
        Assert.Equal(40, ship.Health, 6);
        ship.TakeDamage(1000);
        Run(4);
        Assert.Equal(100, ship.Health);
    }
}
