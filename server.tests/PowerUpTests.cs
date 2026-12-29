using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class PowerUpTests
{
    private const double Tick = 1.0 / 60;
    private static readonly ShipInput Fire = new(false, false, false, Fire: true);
    private readonly World _world = new(3200, 1800);
    private readonly Ship _shooter;
    private readonly Ship _target;

    public PowerUpTests()
    {
        _shooter = _world.AddShipInSpace();
        _target = _world.AddShipInSpace();
        (_shooter.X, _shooter.Y) = (1000, 900); // Points up.
        (_target.X, _target.Y) = (2500, 900);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    private void Tap(Weapon weapon)
    {
        _shooter.SelectWeapon(weapon);
        _shooter.Input = Fire;
        _shooter.Input = default;
        _world.Step(Tick);
    }

    private static Pickup Make(PickupKind kind, int value = 0) => new(1, kind, value, 0, 0, 0, 0);

    [Fact]
    public void An_empty_weapon_cannot_be_chosen_and_switches_back_when_it_runs_out()
    {
        _shooter.SelectWeapon(Weapon.ClusterBomb);
        Assert.Equal(Weapon.Basic, _shooter.Weapon);
        _shooter.SelectWeapon((Weapon)99);
        Assert.Equal(Weapon.Basic, _shooter.Weapon);

        Make(PickupKind.ClusterBomb).GiveTo(_shooter);
        Assert.Equal(Weapon.Basic, _shooter.Weapon); // Collecting doesn't switch.
        for (var i = 0; i < 3; i++)
        {
            Tap(Weapon.ClusterBomb);
            Run(1);
        }
        Assert.Equal(0, _shooter.Ammunition[(int)Weapon.ClusterBomb]);
        Assert.Equal(Weapon.Basic, _shooter.Weapon);
    }

    [Theory]
    [InlineData(PickupKind.Heavy, Weapon.Heavy, 250, 30)]
    [InlineData(PickupKind.ShortLaser, Weapon.ShortLaser, 250, 20)]
    [InlineData(PickupKind.ShortLaser, Weapon.ShortLaser, 500, 0)] // Out of reach.
    [InlineData(PickupKind.LongLaser, Weapon.LongLaser, 500, 40)]
    public void Each_weapon_does_its_own_damage(PickupKind pickup, Weapon weapon, double distance, double damage)
    {
        (_target.X, _target.Y) = (1000, WrapMath.Wrap(900 - distance, 1800));
        Make(pickup).GiveTo(_shooter);
        Tap(weapon);
        Run(0.9);
        Assert.Equal(100 - damage, _target.Health);
    }

    [Fact]
    public void A_laser_goes_through_one_ship_into_the_next_and_across_the_edge()
    {
        var third = _world.AddShipInSpace(1);
        (_shooter.X, _shooter.Y) = (1000, 100);
        (_target.X, _target.Y) = (1000, 20);
        (third.X, third.Y) = (1000, 1650);
        Make(PickupKind.LongLaser).GiveTo(_shooter);
        Tap(Weapon.LongLaser);
        Assert.Equal((60, 60), (_target.Health, third.Health));
        Assert.Single(_world.Beams);
        Run(0.3);
        Assert.Empty(_world.Beams);
    }

    [Fact]
    public void A_cluster_bomb_bursts_into_fragments_and_hurts_but_does_not_destroy_a_healthy_ship()
    {
        Make(PickupKind.ClusterBomb).GiveTo(_shooter);
        Tap(Weapon.ClusterBomb);
        Assert.Equal(ShotKind.Bomb, Assert.Single(_world.Shots).Kind);
        while (_world.Shots.Any(s => s.Kind == ShotKind.Bomb)) _world.Step(Tick);
        Assert.Equal(12, _world.Shots.Count(s => s.Kind == ShotKind.Fragment));
        Run(1);
        Assert.Empty(_world.Shots);

        (_target.X, _target.Y) = (1000, 700);
        Tap(Weapon.ClusterBomb);
        Run(1.5);
        Assert.InRange(_target.Health, 10, 70);
        Assert.Equal(100, _shooter.Health);
    }

    [Fact]
    public void Shield_and_repair_work_and_shields_do_not_grow_without_limit()
    {
        _shooter.TakeDamage(40);
        Make(PickupKind.Repair, 100).GiveTo(_shooter);
        Assert.Equal(100, _shooter.Health);
        for (var i = 0; i < 5; i++) Make(PickupKind.Shield, 50).GiveTo(_shooter);
        Assert.Equal(Ship.MaxShield, _shooter.Shield);
    }

    [Fact]
    public void Destroying_a_ship_gives_points_and_scatters_half_its_coins_for_anyone_to_take()
    {
        (_target.X, _target.Y) = (1000, 700);
        _target.Coins = 101;
        Make(PickupKind.Heavy).GiveTo(_target);
        _target.TakeDamage(95);
        Tap(Weapon.Basic);
        Run(0.4);

        Assert.False(_target.Alive);
        Assert.Equal(Ship.Points, _shooter.Score);
        Assert.Equal(51, _target.Coins);
        Assert.Equal(0, _target.Ammunition[(int)Weapon.Heavy]);
        Assert.Equal(50, _world.Pickups.Sum(p => p.Value));

        (_shooter.X, _shooter.Y) = (_world.Pickups[0].X, _world.Pickups[0].Y);
        _world.Step(Tick);
        Assert.InRange(_shooter.Coins, 25, 50);

        Run(Pickup.Lifetime);
        Assert.Empty(_world.Pickups);
    }

    [Fact]
    public void Rocks_leave_coins_and_power_ups_about_as_often_as_planned()
    {
        var random = new Random(4);
        foreach (var size in RockSize.All)
        {
            var drops = Enumerable.Range(0, 20000).SelectMany(_ => Pickup.Drops(size, random)).ToList();
            var coins = drops.Where(d => d.Kind == PickupKind.Coin).ToList();
            Assert.Equal(size.CoinChance, coins.Count / 20000.0, 0.02);
            Assert.Equal(size.PowerUpChance, (drops.Count - coins.Count) / 20000.0, 0.01);
            Assert.All(coins, c => Assert.Contains(c.Value, new[] { 5, 10, 25 }));
        }
    }

    [Fact]
    public void Shooting_a_rock_gives_points_but_crashing_into_it_does_not()
    {
        var world = new World(3200, 1800, new Random(2));
        var ship = world.AddShip()!;
        while (world.Wave == 0) world.Step(Tick);
        world.Rocks[0].TakeDamage(1000);
        world.Step(Tick);
        Assert.Equal(0, ship.Score);
        world.Rocks.First(r => r.Size == 0).TakeDamage(1000, ship);
        world.Step(Tick);
        Assert.Equal(RockSize.All[0].Points, ship.Score);
    }

    [Fact]
    public void One_huge_rock_and_all_its_pieces_pay_for_a_repair()
    {
        double[] pieces = [1, 2, 4, 8];
        var coins = RockSize.All.Select((size, i) => pieces[i] * size.CoinChance *
            (25 * size.Coin25Chance + 10 * size.Coin10Chance + 5 * (1 - size.Coin25Chance - size.Coin10Chance))).Sum();
        Assert.InRange(coins, 40, 55);
        Assert.True(coins > Shop.Prices[(int)ShopItem.Repair]);
    }

    [Fact]
    public void Shields_and_repairs_come_in_three_sizes_and_stop_at_the_maximum()
    {
        _shooter.TakeDamage(80);
        Make(PickupKind.Repair, 25).GiveTo(_shooter);
        Assert.Equal(45, _shooter.Health);
        Make(PickupKind.Repair, 50).GiveTo(_shooter);
        Assert.Equal(95, _shooter.Health);
        Make(PickupKind.Repair, 100).GiveTo(_shooter);
        Assert.Equal(100, _shooter.Health);

        Make(PickupKind.Shield, 25).GiveTo(_shooter);
        Make(PickupKind.Shield, 50).GiveTo(_shooter);
        Assert.Equal(75, _shooter.Shield);
        Make(PickupKind.Shield, 100).GiveTo(_shooter);
        Assert.Equal(100, _shooter.Shield);
    }

    [Fact]
    public void Drops_start_small_and_get_better_with_each_wave()
    {
        var random = new Random(1);
        List<(PickupKind Kind, int Value)> In(int wave) => [.. Enumerable.Range(0, 30000)
            .SelectMany(_ => Pickup.Drops(RockSize.All[0], random, wave)).Where(d => d.Kind != PickupKind.Coin)];
        double Share(int wave, Func<(PickupKind Kind, int Value), bool> which) => In(wave) is var all ? all.Count(which) / (double)all.Count : 0;

        var first = In(1);
        Assert.DoesNotContain(first, d => d.Value > 25 || d.Kind is PickupKind.LongLaser or PickupKind.ClusterBomb);
        Assert.Contains(first, d => d.Kind == PickupKind.Repair && d.Value == 25);

        var big = new[] { 1, 3, 5, 9 }.Select(wave => Share(wave, d => d.Value >= 50)).ToList();
        var strong = new[] { 1, 3, 5, 9 }.Select(wave => Share(wave, d => d.Kind is PickupKind.LongLaser or PickupKind.ClusterBomb)).ToList();
        Assert.Equal(big.Order(), big);
        Assert.Equal(strong.Order(), strong);
        Assert.InRange(strong[3], 0.3, 0.45);
        Assert.Equal(Share(9, d => d.Value == 100), Share(50, d => d.Value == 100), 0.04);
        Assert.Equal([25, 50, 100], In(9).Where(d => d.Value > 0).Select(d => d.Value).Distinct().Order());
    }
}
