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
    [InlineData(PickupKind.Laser, Weapon.Laser, 750, 0)] // Out of reach.
    [InlineData(PickupKind.Laser, Weapon.Laser, 500, 40)]
    [InlineData(PickupKind.HomingMissile, Weapon.HomingMissile, 400, 20)]
    public void Each_weapon_does_its_own_damage(PickupKind pickup, Weapon weapon, double distance, double damage)
    {
        (_target.X, _target.Y) = (1000, WrapMath.Wrap(900 - distance, 1800));
        _shooter.Hero = Hero.Vega; // The others don't do the same damage everywhere.
        Make(pickup).GiveTo(_shooter);
        Tap(weapon);
        Run(0.9);
        Assert.Equal(100 - damage, _target.Health);
    }

    /// <summary>Whether a missile hits a ship this far ahead and to the side, that flies sideways at this speed.</summary>
    private bool MissileHits(double ahead, double aside, double speed)
    {
        (_target.X, _target.Y) = (1000 + aside, 900 - ahead);
        _target.VelocityX = speed;
        _shooter.AddAmmunition(Weapon.HomingMissile);
        Tap(Weapon.HomingMissile);
        Run(1.6);
        Assert.Empty(_world.Shots);
        return _target.Health < 100;
    }

    [Theory]
    [InlineData(500, 0, 0, true)]
    [InlineData(500, 120, 0, true)] // An ordinary shot would miss this.
    [InlineData(500, -120, 0, true)]
    [InlineData(500, 0, 150, true)] // It follows a ship that drifts.
    [InlineData(500, 0, 450, false)] // But not one that hurries aside.
    [InlineData(300, 280, 0, false)] // Too far to the side.
    public void A_missile_homes_in_a_little(double ahead, double aside, double speed, bool hits) => Assert.Equal(hits, MissileHits(ahead, aside, speed));

    [Fact]
    public void A_missile_ignores_teammates_and_those_who_are_protected()
    {
        var friend = _world.AddShipInSpace(_shooter.Side);
        (friend.X, friend.Y) = (1080, 600);
        _target.X = 3000;
        _shooter.AddAmmunition(Weapon.HomingMissile);
        Tap(Weapon.HomingMissile);
        Run(0.9);
        Assert.Equal(1000, Assert.Single(_world.Shots).X, 6);

        (_target.X, _target.Y) = (1080, 600);
        _target.ExtendProtection(10);
        Run(1);
        Tap(Weapon.HomingMissile);
        Run(0.9);
        Assert.Equal(1000, Assert.Single(_world.Shots).X, 6);
    }

    [Fact]
    public void A_ship_has_room_for_ten_missiles_and_pays_only_for_those_that_fit()
    {
        (_shooter.Coins, _shooter.InBase) = (100, true);
        Assert.True(Shop.TryBuy(_shooter, ShopItem.HomingMissile));
        Assert.Equal((60, 5), (_shooter.Coins, _shooter.Ammunition[(int)Weapon.HomingMissile]));
        _shooter.AddAmmunition(Weapon.HomingMissile, 3);
        Assert.True(Shop.TryBuy(_shooter, ShopItem.HomingMissile));
        Assert.Equal((44, 10), (_shooter.Coins, _shooter.Ammunition[(int)Weapon.HomingMissile]));
        Assert.False(Shop.TryBuy(_shooter, ShopItem.HomingMissile));
        Assert.False(Make(PickupKind.HomingMissile).GiveTo(_shooter)); // Left for someone else.
        Assert.Equal((44, 10), (_shooter.Coins, _shooter.Ammunition[(int)Weapon.HomingMissile]));
    }

    [Fact]
    public void A_laser_goes_through_one_ship_into_the_next_and_across_the_edge()
    {
        var third = _world.AddShipInSpace(1);
        (_shooter.X, _shooter.Y) = (1000, 100);
        (_target.X, _target.Y) = (1000, 20);
        (third.X, third.Y) = (1000, 1650);
        Make(PickupKind.Laser).GiveTo(_shooter);
        Tap(Weapon.Laser);
        Assert.Equal((60, 60), (_target.Health, third.Health));
        Assert.Single(_world.Beams);
        Run(0.3);
        Assert.Empty(_world.Beams);
    }

    [Fact]
    public void A_cluster_bomb_splits_twice_and_keeps_flying_forward()
    {
        _target.X = 3000; // Out of the way.
        Make(PickupKind.ClusterBomb).GiveTo(_shooter);
        Tap(Weapon.ClusterBomb);
        Assert.Equal(ShotKind.Bomb, Assert.Single(_world.Shots).Kind);
        while (_world.Shots.Any(s => s.Kind == ShotKind.Bomb)) _world.Step(Tick);
        Assert.Equal((5, 5), (_world.Shots.Count(s => s.Kind == ShotKind.Bomblet), _world.Shots.Count));
        while (_world.Shots.Any(s => s.Kind == ShotKind.Bomblet)) _world.Step(Tick);
        Assert.Equal((20, 20), (_world.Shots.Count(s => s.Kind == ShotKind.Fragment), _world.Shots.Count));
        Assert.All(_world.Shots, s => Assert.True(s.VelocityX * Math.Cos(_shooter.Angle) + s.VelocityY * Math.Sin(_shooter.Angle) > 280)); // The way that it was fired.
        for (var i = 0; i < 45; i++) _world.Step(Tick);
        Assert.NotEmpty(_world.Shots);
        for (var i = 0; i < 5; i++) _world.Step(Tick);
        Assert.Empty(_world.Shots);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(200)]
    [InlineData(330)]
    public void All_or_most_of_a_cluster_bomb_hits_a_base(double away) => Assert.InRange(BombBase(away), 160, 200);

    [Fact]
    public void A_ship_that_stands_still_cannot_bomb_a_base_from_where_its_gun_does_not_answer()
    {
        Assert.InRange(BombBase(650), 80, 160);
        Assert.Equal(0, BombBase(BaseGun.AnswerRange + 30 - 130));
    }

    /// <summary>What one bomb takes from a base, from this far outside it.</summary>
    private static double BombBase(double away)
    {
        var world = new World(3200, 1800, null, new MatchRules { Opening = 0, BaseSafe = 0 });
        var ship = world.AddShip(0)!;
        world.AddShip(1);
        world.Step(Tick);
        var home = world.Bases[1];
        home.Vulnerable = true;
        (ship.X, ship.Y, ship.Angle, ship.InBase) = (home.X - home.Radius - away, home.Y, 0, false);
        ship.AddAmmunition(Weapon.ClusterBomb);
        ship.SelectWeapon(Weapon.ClusterBomb);
        ship.Input = new ShipInput(false, false, false, Fire: true);
        world.Step(Tick);
        ship.Input = default;
        for (var i = 0; i < 110; i++) world.Step(Tick);
        return HomeBase.MaxShield - home.Shield;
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

    [Theory]
    [InlineData(Difficulty.Easy, HelpLevel.None, 400)]
    [InlineData(Difficulty.Easy, HelpLevel.Some, 300)]
    [InlineData(Difficulty.Easy, HelpLevel.Lots, 200)]
    [InlineData(Difficulty.Moderate, HelpLevel.Lots, 300)] // As with some.
    [InlineData(Difficulty.Hard, HelpLevel.Lots, 400)] // As with none.
    public void Help_makes_a_destroyed_ship_lose_fewer_coins(Difficulty difficulty, HelpLevel help, int lost)
    {
        _world.SetDifficulty(difficulty);
        _target.Help = help;
        _target.Coins = 801;
        Run(Ship.ProtectedSeconds + 0.1);
        _target.TakeDamage(1000);
        _world.Step(Tick);
        Assert.False(_target.Alive);
        Assert.Equal((801 - lost, lost), (_target.Coins, _world.Pickups.Sum(p => p.Value)));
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
        Make(PickupKind.Repair, 100).GiveTo(_shooter); // Saved, and used by hand.
        Assert.True(_shooter.UseSaved(PickupKind.Repair));
        Assert.Equal(100, _shooter.Health);

        Make(PickupKind.Shield, 25).GiveTo(_shooter);
        Make(PickupKind.Shield, 50).GiveTo(_shooter);
        Assert.Equal(75, _shooter.Shield);
        Make(PickupKind.Shield, 100).GiveTo(_shooter);
        Assert.True(_shooter.UseSaved(PickupKind.Shield));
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
        Assert.DoesNotContain(first, d => d.Value > 25 || d.Kind is PickupKind.Laser or PickupKind.ClusterBomb);
        Assert.Contains(first, d => d.Kind == PickupKind.Repair && d.Value == 25);

        var big = new[] { 1, 3, 5, 9 }.Select(wave => Share(wave, d => d.Value >= 50)).ToList();
        var strong = new[] { 1, 3, 5, 9 }.Select(wave => Share(wave, d => d.Kind is PickupKind.Laser or PickupKind.ClusterBomb)).ToList();
        Assert.Equal(big.Order(), big);
        Assert.Equal(strong.Order(), strong);
        Assert.InRange(strong[3], 0.3, 0.45);
        Assert.Equal(Share(9, d => d.Value == 100), Share(50, d => d.Value == 100), 0.04);
        Assert.Equal([25, 50, 100], In(9).Where(d => d.Value > 0).Select(d => d.Value).Distinct().Order());
    }

    [Fact]
    public void Loot_has_the_wanted_levels_and_varies()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            DropLevel[] levels = [DropLevel.Rare, DropLevel.Rare, DropLevel.Good, DropLevel.Good, DropLevel.Good];
            var loot = Pickup.Loot(levels, new Random(seed)).ToList();
            Assert.Equal(levels, loot.Select(l => new Pickup(1, l.Kind, l.Value, 0, 0, 0, 0).Level));
            Assert.Equal(5, loot.Distinct().Count());
        }
    }

    [Fact]
    public void Health_and_shield_that_do_not_fit_are_saved_for_later()
    {
        Assert.True(Make(PickupKind.Repair, 50).GiveTo(_shooter)); // Not damaged.
        _shooter.TakeDamage(30);
        Make(PickupKind.Repair, 25).GiveTo(_shooter); // All of it fits.
        Assert.Equal(95, _shooter.Health);
        Make(PickupKind.Repair, 25).GiveTo(_shooter);
        Assert.Equal([25, 50], _shooter.SavedHealth);
        Assert.Equal(95, _shooter.Health);

        _shooter.TakeDamage(35); // 40 missing: 25 fits, and 50 would waste some.
        Assert.True(_shooter.UseSaved(PickupKind.Repair));
        Assert.Equal(85, _shooter.Health);
        Assert.True(_shooter.UseSaved(PickupKind.Repair));
        Assert.Equal(100, _shooter.Health);
        Assert.False(_shooter.UseSaved(PickupKind.Repair)); // Nothing left.
        Assert.False(_shooter.UseSaved(PickupKind.Heavy));
    }

    [Fact]
    public void Only_three_are_saved_the_rest_stays_in_space_and_all_are_lost_with_the_ship()
    {
        Make(PickupKind.Shield, 100).GiveTo(_shooter);
        for (var i = 0; i < 3; i++) Assert.True(Make(PickupKind.Shield, 50).GiveTo(_shooter));
        Assert.False(_shooter.UseSaved(PickupKind.Shield)); // Already full, so nothing is wasted.
        var fourth = Make(PickupKind.Shield, 50);
        Assert.False(fourth.IsUsefulTo(_shooter) || fourth.GiveTo(_shooter));
        Assert.Equal(3, _shooter.SavedShield.Count);

        _shooter.TakeDamage(10);
        Assert.True(fourth.GiveTo(_shooter)); // Better than nothing.
        Assert.Equal((100, 3), (_shooter.Shield, _shooter.SavedShield.Count));

        _shooter.TakeDamage(1000);
        Assert.Empty(_shooter.SavedShield);
    }

    [Fact]
    public void Computers_use_what_they_have_saved()
    {
        var world = new World(3200, 1800);
        world.SetComputers(1, 1);
        world.AddShip(0);
        var computer = world.Ships.First(world.IsComputer);
        Make(PickupKind.Repair, 50).GiveTo(computer);
        computer.Hero = Hero.Bulk;
        computer.TakeDamage(60);
        for (var i = 0; i < 120; i++) world.Step(Tick);
        Assert.Equal(90, computer.Health);
        Assert.Empty(computer.SavedHealth);
    }

    [Theory]
    [InlineData(Difficulty.Easy, 15, true)]
    [InlineData(Difficulty.Easy, 17, false)]
    [InlineData(Difficulty.Moderate, 15, true)]
    [InlineData(Difficulty.Moderate, 17, false)]
    [InlineData(Difficulty.Hard, 15, true)]
    [InlineData(Difficulty.Hard, 17, false)]
    public void Without_help_a_ship_picks_up_what_it_touches_on_any_difficulty(Difficulty difficulty, double away, bool taken)
    {
        _world.SetDifficulty(difficulty);
        var coins = _shooter.Coins;
        _world.AddPickup(new Pickup(900, PickupKind.Coin, 25, _shooter.X + _shooter.Radius + away, _shooter.Y, 0, 0));
        _world.Step(Tick);
        Assert.Equal(taken ? 25 : 0, _shooter.Coins - coins);
        Assert.Equal(taken ? 0 : 1, _world.Pickups.Count);
    }

    [Theory]
    [InlineData(Difficulty.Easy, HelpLevel.Some, 40)]
    [InlineData(Difficulty.Easy, HelpLevel.Lots, 76)]
    [InlineData(Difficulty.Moderate, HelpLevel.Some, 40)]
    [InlineData(Difficulty.Tough, HelpLevel.Some, 40)]
    public void Help_is_only_for_the_player_who_wants_it(Difficulty difficulty, HelpLevel help, double reach)
    {
        _world.SetDifficulty(difficulty);
        _shooter.Help = help;
        var (helped, other) = (_shooter.Coins, _target.Coins);
        foreach (var ship in new[] { _shooter, _target }) _world.AddPickup(new Pickup(900, PickupKind.Coin, 25, ship.X + ship.Radius + reach - 1, ship.Y, 0, 0));
        _world.Step(Tick);
        Assert.Equal((helped + 25, other), (_shooter.Coins, _target.Coins));
        _world.AddPickup(new Pickup(901, PickupKind.Coin, 25, _shooter.X + _shooter.Radius + reach + 1, _shooter.Y, 0, 0));
        _world.Step(Tick);
        Assert.Equal(helped + 25, _shooter.Coins);
    }

    [Theory]
    [InlineData(Difficulty.Moderate, 40)] // As with some.
    [InlineData(Difficulty.Tough, 40)]
    [InlineData(Difficulty.Hard, 16)] // As with none.
    public void Harder_games_allow_less_help_but_remember_what_was_wanted(Difficulty difficulty, double reach)
    {
        _shooter.Help = HelpLevel.Lots;
        _world.SetDifficulty(difficulty);
        var coins = _shooter.Coins;
        _world.AddPickup(new Pickup(900, PickupKind.Coin, 25, _shooter.X + _shooter.Radius + reach + 1, _shooter.Y, 0, 0));
        _world.Step(Tick);
        Assert.Equal(coins, _shooter.Coins);
        _world.AddPickup(new Pickup(901, PickupKind.Coin, 25, _shooter.X + _shooter.Radius + reach - 1, _shooter.Y, 0, 0));
        _world.Step(Tick);
        Assert.Equal(coins + 25, _shooter.Coins);
        _world.SetDifficulty(Difficulty.Easy);
        Assert.Equal(HelpLevel.Lots, _world.HelpFor(_shooter));
    }

    [Theory]
    [InlineData(Difficulty.Easy, HelpLevel.None, 0)]
    [InlineData(Difficulty.Easy, HelpLevel.Some, 2)]
    [InlineData(Difficulty.Easy, HelpLevel.Lots, 5)]
    [InlineData(Difficulty.Moderate, HelpLevel.Lots, 2)] // As with some.
    [InlineData(Difficulty.Hard, HelpLevel.Lots, 0)] // As with none.
    public void Help_heals_a_ship_slowly_wherever_it_is(Difficulty difficulty, HelpLevel help, double healed)
    {
        _world.SetDifficulty(difficulty);
        _shooter.Help = help;
        Run(Ship.ProtectedSeconds + 0.1);
        _shooter.TakeDamage(50);
        _target.TakeDamage(50);
        var (helped, other) = (_shooter.Health, _target.Health);
        Run(10);
        Assert.Equal(healed, _shooter.Health - helped, 6);
        Assert.Equal(other, _target.Health);
    }

    [Fact]
    public void Help_never_heals_beyond_full_health_or_brings_back_a_destroyed_ship()
    {
        _world.SetDifficulty(Difficulty.Easy);
        _shooter.Help = HelpLevel.Lots;
        Run(Ship.ProtectedSeconds + 0.1);
        _shooter.TakeDamage(1);
        Run(4);
        Assert.Equal(_shooter.MaxHealth, _shooter.Health);
        _shooter.TakeDamage(1000);
        Run(1);
        Assert.False(_shooter.Alive);
    }

    [Fact]
    public void A_computer_that_takes_over_a_ship_gets_no_help()
    {
        var world = new World(3200, 1800);
        world.SetTeams(1, fillPlaces: true);
        var (first, second) = (world.AddShip(0)!, world.AddShip(1)!);
        (first.Help, second.Help) = (HelpLevel.Lots, HelpLevel.Some);
        world.RemoveShip(first);
        Assert.True(world.IsComputer(first));
        Assert.Equal((HelpLevel.None, HelpLevel.Some), (first.Help, second.Help));
    }

    [Fact]
    public void The_nearest_ship_gets_what_two_can_reach()
    {
        (_target.X, _target.Y) = (_shooter.X + 90, _shooter.Y);
        _shooter.Help = _target.Help = HelpLevel.Some;
        var (first, second) = (_shooter.Coins, _target.Coins);
        _world.AddPickup(new Pickup(900, PickupKind.Coin, 25, _shooter.X + 55, _shooter.Y, 0, 0));
        _world.Step(Tick);
        Assert.Equal((first, second + 25), (_shooter.Coins, _target.Coins));
    }
}
