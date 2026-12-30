using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class HomeBaseTests
{
    private const double Tick = 1.0 / 60;
    private readonly World _world = new(3200, 1800);
    private readonly Ship _home;
    private readonly Ship _enemy;

    public HomeBaseTests()
    {
        _home = _world.AddShipInSpace();
        _enemy = _world.AddShipInSpace();
        (_home.X, _home.Y) = (800, 900); // In the middle of its own base.
        (_enemy.X, _enemy.Y) = (800, 1300); // Points up, at the base.
        _world.Step(Tick);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    [Theory]
    [InlineData(Weapon.Basic)]
    [InlineData(Weapon.Heavy)]
    [InlineData(Weapon.LongLaser)]
    [InlineData(Weapon.ClusterBomb)]
    public void Nothing_that_is_fired_from_outside_hurts_a_ship_in_its_base(Weapon weapon)
    {
        if (weapon != Weapon.Basic) _enemy.AddAmmunition(weapon);
        _enemy.SelectWeapon(weapon);
        _enemy.Input = new ShipInput(false, false, false, Fire: true);
        _world.Step(Tick);
        if (weapon == Weapon.LongLaser) Assert.InRange(_world.Beams[0].Length, 200, 260); // Stops at the edge.
        Run(3);
        Assert.True(_home.InBase);
        Assert.Equal(100, _home.Health);
    }

    [Fact]
    public void A_ship_that_flies_in_at_full_speed_glides_to_a_stop_inside()
    {
        (_enemy.X, _enemy.Y) = (2400, 200);
        (_home.X, _home.Y, _home.VelocityX, _home.VelocityY) = (800, 1100, 0, -Ship.MaxSpeed);
        Run(1);
        Assert.False(_home.CanShop); // Not at once.
        Run(4);
        Assert.True(_home.InBase);
        Assert.Equal((0, 0), (_home.VelocityX, _home.VelocityY));
    }

    [Fact]
    public void Thrusting_out_of_the_base_is_as_quick_as_in_space()
    {
        (_enemy.X, _enemy.Y, _enemy.Angle) = (2400, 200, 0);
        _home.Angle = 0;
        _home.Input = _enemy.Input = new ShipInput(false, false, true);
        Run(0.5);
        Assert.True(_home.InBase);
        Assert.Equal(_enemy.VelocityX, _home.VelocityX, 6);
    }

    [Fact]
    public void Ships_of_the_other_side_bounce_off_unhurt()
    {
        _enemy.Input = new ShipInput(false, false, true);
        for (var i = 0; i < 300; i++)
        {
            _world.Step(Tick);
            Assert.True(Math.Abs(_enemy.Y - 900) >= HomeBase.Size);
        }
        Assert.False(_enemy.InBase);
        Assert.Equal((100, 100), (_enemy.Health, _home.Health));
    }

    [Fact]
    public void Rocks_bounce_off()
    {
        var rock = new Rock(1, 0, 800, 1100, 0, -100);
        for (var i = 0; i < 120; i++)
        {
            rock.Step(Tick, 3200, 1800);
            _world.Bases[0].KeepOut(rock, 3200, 1800);
        }
        Assert.True(rock.VelocityY > 0);
        Assert.True(rock.Y > 900 + HomeBase.Size + rock.Radius - 1);
    }

    [Fact]
    public void A_ship_cannot_fire_from_its_base_or_waste_ammunition_there()
    {
        _home.AddAmmunition(Weapon.Heavy);
        _home.SelectWeapon(Weapon.Heavy);
        _home.Input = new ShipInput(false, false, false, Fire: true);
        Run(1);
        Assert.Empty(_world.Shots);
        Assert.Equal(40, _home.Ammunition[(int)Weapon.Heavy]);
    }

    [Fact]
    public void Buying_needs_the_base_a_slow_ship_and_enough_coins()
    {
        _home.Coins = 60;
        Assert.True(Shop.TryBuy(_home, ShopItem.Heavy));
        Assert.Equal((30, 40), (_home.Coins, _home.Ammunition[(int)Weapon.Heavy]));
        Assert.False(Shop.TryBuy(_home, ShopItem.LongLaser)); // Too expensive.
        Assert.False(Shop.TryBuy(_home, (ShopItem)99));

        _home.VelocityX = 200;
        Assert.False(Shop.TryBuy(_home, ShopItem.Heavy)); // Too fast.
        _enemy.Coins = 1000;
        Assert.False(Shop.TryBuy(_enemy, ShopItem.Heavy)); // Not at home.
        Assert.Equal((30, 1000), (_home.Coins, _enemy.Coins));
    }

    [Fact]
    public void Things_you_have_no_use_for_cost_nothing()
    {
        _home.Coins = 1000;
        Assert.False(Shop.TryBuy(_home, ShopItem.Repair));
        _home.Shield = Ship.MaxShield;
        Assert.False(Shop.TryBuy(_home, ShopItem.Shield));
        Assert.Equal(1000, _home.Coins);

        _home.Shield = 0;
        _home.TakeDamage(50);
        Assert.True(Shop.TryBuy(_home, ShopItem.Repair));
        Assert.False(Shop.TryBuy(_home, ShopItem.Repair)); // Already on its way.
        Run(6);
        Assert.Equal((100, 987), (_home.Health, _home.Coins)); // 1 coin for each 4 health.

        _home.TakeDamage(90);
        _home.Coins = 10;
        Assert.True(Shop.TryBuy(_home, ShopItem.Repair)); // As much as the coins are enough for.
        Run(6);
        Assert.Equal((50, 0), (Math.Round(_home.Health, 6), _home.Coins));
        Assert.False(Shop.TryBuy(_home, ShopItem.Repair));
    }

    [Fact]
    public void A_repair_takes_time_and_you_can_shop_meanwhile_and_get_coins_back_when_you_leave()
    {
        _home.Coins = 100;
        _home.TakeDamage(80);
        Assert.True(Shop.TryBuy(_home, ShopItem.Repair));
        Assert.Equal((20, 80), (_home.Health, _home.Coins)); // Nothing at once.
        Run(2);
        Assert.Equal(40, _home.Health, 1);
        Assert.True(Shop.TryBuy(_home, ShopItem.Heavy));
        Run(2);
        Assert.Equal(60, _home.Health, 1);
        Assert.Equal(50, _home.Coins);

        (_home.X, _home.Y) = (1600, 100); // Leaves with half of it done.
        Run(1);
        Assert.Equal(60, _home.Health, 1);
        Assert.Equal((0, 60), (_home.Repairing, _home.Coins));
    }

    [Fact]
    public void Bought_shield_loads_gradually_next_to_a_repair_and_an_upgrade()
    {
        _home.Coins = 250;
        _home.TakeDamage(80);
        Assert.True(Shop.TryBuy(_home, ShopItem.Repair));
        Assert.True(Shop.TryBuy(_home, ShopItem.ShipUpgrade));
        Assert.True(Shop.TryBuy(_home, ShopItem.Shield));
        Assert.Equal((0, 40), (_home.Shield, _home.Coins));
        Run(2);
        Assert.Equal((20, 40), (Math.Round(_home.Shield, 6), Math.Round(_home.Health, 6)));

        Assert.True(Shop.TryBuy(_home, ShopItem.Shield)); // More comes after it.
        _home.Coins = 100;
        Assert.False(Shop.TryBuy(_home, ShopItem.Shield)); // 100 are here or on their way.
        Run(8.1);
        Assert.Equal((100, 0, 100, 1), (_home.Shield, _home.ShieldComing, _home.Coins, _home.Level));
    }

    [Fact]
    public void Shield_that_did_not_load_is_paid_back()
    {
        _home.Coins = 40;
        Assert.True(Shop.TryBuy(_home, ShopItem.Shield));
        Run(2.5);
        var (x, y) = (_home.X, _home.Y);
        (_home.X, _home.Y) = (1600, 100); // Leaves with half of it.
        Run(1);
        Assert.Equal((25, 0, 20), (Math.Round(_home.Shield, 6), _home.ShieldComing, _home.Coins));

        (_home.X, _home.Y, _home.VelocityX, _home.VelocityY, _home.Coins) = (x, y, 0, 0, 40);
        Run(0.1);
        Assert.True(Shop.TryBuy(_home, ShopItem.Shield));
        _home.AddShield(75); // A teammate's shield fills it up.
        Run(0.1);
        Assert.Equal((100, 0, 40), (_home.Shield, _home.ShieldComing, _home.Coins));
    }

    [Fact]
    public void Ships_are_upgraded_one_step_at_a_time_and_kept_after_being_destroyed()
    {
        _home.Coins = 400;
        Assert.True(Shop.TryBuy(_home, ShopItem.ShipUpgrade));
        Assert.False(Shop.TryBuy(_home, ShopItem.ShipUpgrade)); // One at a time.
        Run(4.9);
        Assert.Equal((0, 250), (_home.Level, _home.Coins));
        Run(0.2);
        Assert.Equal((1, 150, 0), (_home.Level, _home.Health, _home.Upgrading));

        Assert.True(Shop.TryBuy(_home, ShopItem.ShipUpgrade));
        Run(5.1);
        Assert.Equal((2, 200, 0), (_home.Level, _home.Health, _home.Coins));
        _home.Coins = 1000;
        Assert.False(Shop.TryBuy(_home, ShopItem.ShipUpgrade)); // Nothing is better.

        _home.TakeDamage(1000);
        Run(4);
        Assert.True(_home.Alive);
        Assert.Equal(2, _home.Level);
    }

    [Fact]
    public void An_upgrade_and_a_repair_go_on_at_the_same_time()
    {
        _home.Coins = 170;
        _home.TakeDamage(80);
        Assert.True(Shop.TryBuy(_home, ShopItem.Repair));
        Assert.True(Shop.TryBuy(_home, ShopItem.ShipUpgrade));
        Run(5.1);
        Assert.Equal(1, _home.Level);
        Assert.Equal(121, _home.Health, 1); // 20 left, 51 repaired and 50 new.
        Run(3);
        Assert.Equal((150, 0, 0), (_home.Health, _home.Repairing, _home.Coins));
    }

    [Fact]
    public void An_upgrade_does_not_repair_and_leaving_early_gives_the_coins_back()
    {
        _home.Coins = 150;
        _home.TakeDamage(80);
        Assert.True(Shop.TryBuy(_home, ShopItem.ShipUpgrade));
        Run(3);
        var (x, y) = (_home.X, _home.Y);
        (_home.X, _home.Y) = (1600, 100);
        Run(0.1);
        Assert.Equal((0, 150, 0), (_home.Level, _home.Coins, _home.Upgrading));

        (_home.X, _home.Y, _home.VelocityX, _home.VelocityY) = (x, y, 0, 0);
        Run(0.1);
        Assert.True(Shop.TryBuy(_home, ShopItem.ShipUpgrade)); // Starts over.
        Run(4.9);
        Assert.Equal(0, _home.Level);
        Run(0.2);
        Assert.Equal((1, 70), (_home.Level, Math.Round(_home.Health, 6))); // Still 80 missing.
    }

    [Fact]
    public void Everyone_starts_apart_in_their_own_base()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var world = new World(3200, 1800, new Random(seed));
            for (var i = 0; i < World.MaxShips; i++) world.AddShip();
            foreach (var ship in world.Ships)
            {
                Assert.True(ship.InBase && !ship.Solid);
                Assert.True(world.Bases[ship.Side].Shelters(ship, 3200, 1800));
                foreach (var other in world.Ships.Where(o => o != ship))
                    Assert.True(Math.Sqrt(Math.Pow(ship.X - other.X, 2) + Math.Pow(ship.Y - other.Y, 2)) > 70);
            }
        }
    }

    [Fact]
    public void A_destroyed_ship_comes_back_in_its_base_and_is_protected_for_a_moment_after_leaving()
    {
        (_enemy.X, _enemy.Y) = (1600, 100);
        _enemy.TakeDamage(1000);
        Run(Ship.RespawnSeconds - 0.1);
        Assert.False(_enemy.Alive);
        Run(0.2);
        Assert.True(_enemy.Alive && _enemy.InBase && _enemy.CanShop);

        Run(10); // Take all the time you need.
        Assert.Equal(Ship.ProtectedSeconds, _enemy.ProtectedFor);
        _enemy.Input = new ShipInput(false, false, Thrust: true);
        while (_enemy.InBase) _world.Step(Tick);
        Assert.False(_enemy.Solid);
        _enemy.Input = default;
        Run(Ship.ProtectedSeconds + 0.1);
        Assert.True(_enemy.Solid);
    }
}
