using Asteroids.Server.Game;
using Xunit.Abstractions;

namespace Asteroids.Server.Tests;

public class MatchTests
{
    private const double Tick = 1.0 / 60;
    private readonly ITestOutputHelper output;
    private static readonly MatchRules Rules = new() { Opening = 2, BaseSafe = 1, BaseSalesEnd = 30, Length = 40, Results = 3 };
    private readonly World _world = new(3200, 1800, rules: Rules);
    private readonly Ship _comet;
    private readonly Ship _meteor;

    public MatchTests(ITestOutputHelper output)
    {
        this.output = output;
        _comet = _world.AddShip(0)!;
        _meteor = _world.AddShip(1)!;
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) _world.Step(Tick);
    }

    /// <summary>Puts the comet below the other base, pointing at it.</summary>
    private void GoToEnemyBase()
    {
        (_comet.X, _comet.Y, _comet.Angle) = (2400, 1200, -Math.PI / 2);
        _world.Step(Tick);
    }

    [Fact]
    public void The_opening_keeps_everyone_at_home_with_coins_for_small_things()
    {
        Assert.Equal((MatchPhase.Opening, 1), (_world.Phase, _world.MatchNumber));
        Assert.Equal(30, _comet.Coins);
        _comet.Input = new ShipInput(false, false, Thrust: true);
        Run(1.9);
        Assert.True(_comet.InBase);
        _comet.Input = default;

        Assert.True(_world.Buy(_comet, ShopItem.StarterHeavy));
        Assert.True(_world.Buy(_comet, ShopItem.StarterShield));
        Assert.False(_world.Buy(_comet, ShopItem.StarterMissiles)); // Only 5 coins left.
        Assert.Equal((5, 10, 20), (_comet.Coins, _comet.Ammunition[(int)Weapon.Heavy], _comet.ShieldComing));

        Run(0.2);
        Assert.Equal(MatchPhase.Playing, _world.Phase);
        (_comet.X, _comet.Coins) = (1500, 30);
        Run(0.1);
        (_comet.X, _comet.Y) = (800, 900);
        Run(0.1);
        Assert.False(_world.Buy(_comet, ShopItem.StarterHeavy)); // Too late.
        Assert.True(_world.Buy(_comet, ShopItem.Heavy));
    }

    [Fact]
    public void A_base_is_safe_at_first_and_then_loses_its_shield_before_its_health()
    {
        Run(2.05);
        var home = _world.Bases[1];
        home.TakeDamage(50, _comet);
        Assert.Equal(HomeBase.MaxShield, home.Shield);

        Run(1);
        home.TakeDamage(50, _meteor); // Its own team can't hurt it.
        Assert.Equal(HomeBase.MaxShield, home.Shield);
        GoToEnemyBase();
        _comet.Input = new ShipInput(false, false, false, Fire: true);
        _world.Step(Tick);
        _comet.Input = default;
        Run(1);
        Assert.Equal((990, 3000, 10), (home.Shield, home.Health, _comet.DamageDone));

        home.TakeDamage(1200, _comet);
        Assert.Equal((0, 2790), (home.Shield, home.Health));
        Assert.Equal(HomeBase.Core, home.Radius);
        _comet.AddAmmunition(Weapon.Laser);
        _comet.SelectWeapon(Weapon.Laser);
        GoToEnemyBase();
        _comet.Input = new ShipInput(false, false, false, Fire: true);
        _world.Step(Tick);
        Assert.Equal(2750, home.Health);
        Assert.Equal(_meteor.MaxHealth, _meteor.Health); // Still safe in there.
    }

    [Fact]
    public void Shield_and_slow_healing_can_be_bought_until_late_in_the_match()
    {
        Run(3.1);
        var home = _world.Bases[0];
        _comet.Coins = 1000;
        home.TakeDamage(1600, _meteor);
        Assert.Equal(2400, home.Health);
        Assert.True(_world.Buy(_comet, ShopItem.BaseShield));
        Assert.True(_world.Buy(_comet, ShopItem.BaseHealing));
        Assert.False(_world.Buy(_comet, ShopItem.BaseHealing)); // One at a time.
        Assert.Equal((0, 865), (home.Shield, _comet.Coins));
        Run(2.5);
        Assert.Equal((2400, 0), (home.Health, home.Shield)); // Was hit just now.
        Run(3.5);
        Assert.InRange(home.Health, 2450, 2470);
        Assert.InRange(home.Shield, 40, 60);
        for (var i = 0; i < 9; i++) _world.Buy(_comet, ShopItem.BaseShield);
        Assert.Equal(HomeBase.MaxShield, home.Shield + home.ShieldComing, 0.001); // Those to come count too.
        Assert.Equal(805, _comet.Coins);
        home.TakeDamage(30, _meteor); // Stops the building for a while, but nothing that was paid for is lost.
        var (shield, coming) = (home.Shield, home.ShieldComing);
        Run(2.5);
        Assert.Equal((shield, coming), (home.Shield, home.ShieldComing));

        Run(25);
        home.TakeDamage(1000, _meteor);
        Assert.False(_world.Buy(_comet, ShopItem.BaseShield));
    }

    [Fact]
    public void A_base_without_damage_has_no_use_for_shield_or_healing()
    {
        Run(3.1);
        _comet.Coins = 1000;
        Assert.False(_world.Buy(_comet, ShopItem.BaseShield));
        Assert.False(_world.Buy(_comet, ShopItem.BaseHealing));
        Assert.Equal(1000, _comet.Coins);
        _world.Bases[0].TakeDamage(100, _meteor);
        Assert.True(_world.Buy(_comet, ShopItem.BaseShield));
        Assert.False(_world.Buy(_comet, ShopItem.BaseShield)); // The rest is on its way.
        Assert.Equal(940, _comet.Coins);
    }

    [Fact]
    public void A_destroyed_base_ends_the_match_and_a_new_one_starts_with_everyone_equal()
    {
        Run(3.1);
        _comet.Coins = 900;
        Assert.True(_world.Buy(_comet, ShopItem.ShipUpgrade));
        Run(5.1);
        Assert.Equal(1, _comet.Level);
        GoToEnemyBase();
        _meteor.InBase = false;
        _meteor.TakeDamage(1000, _comet);
        _world.Bases[1].TakeDamage(9999, _comet);
        _world.Step(Tick);
        Assert.Equal((MatchPhase.Results, 0), (_world.Phase, _world.Winner));
        Assert.Equal((4000 + _meteor.MaxHealth, 1, Ship.Points), (_comet.DamageDone, _comet.Kills, _comet.Score));
        Assert.Equal((0, 1), (_comet.Deaths, _meteor.Deaths));
        Assert.False(_world.Buy(_comet, ShopItem.Heavy));
        _comet.Input = new ShipInput(false, false, false, Fire: true);
        Run(2.8);
        Assert.Empty(_world.Shots);

        Run(0.3);
        Assert.Equal((MatchPhase.Opening, 2), (_world.Phase, _world.MatchNumber));
        Assert.Equal((0, 30, 0, 0.0, 0), (_comet.Score, _comet.Coins, _comet.Level, _comet.DamageDone, _comet.Kills));
        Assert.Equal(0, _meteor.Deaths);
        Assert.True(_comet.InBase && _meteor.InBase && _meteor.Alive);
        Assert.Equal((3000, 1000), (_world.Bases[1].Health, _world.Bases[1].Shield));
        Assert.Null(_world.Winner);
    }

    [Fact]
    public void Results_are_skipped_when_everyone_is_ready_and_computers_always_are()
    {
        _world.SetComputers(1, 2);
        Run(3.1);
        _world.Bases[0].TakeDamage(9999, _meteor);
        _world.Step(Tick);
        Assert.Equal(1, _world.Winner);
        _comet.Ready = true;
        _world.Step(Tick);
        Assert.Equal(MatchPhase.Results, _world.Phase);
        _meteor.Ready = true;
        _world.Step(Tick);
        Assert.Equal(MatchPhase.Opening, _world.Phase);
        Assert.False(_comet.Ready);
    }

    [Fact]
    public void When_time_is_up_the_base_in_the_best_shape_wins()
    {
        Run(3.1);
        _world.Bases[0].TakeDamage(10, _meteor);
        Run(40);
        Assert.Equal((MatchPhase.Results, 1), (_world.Phase, _world.Winner));
        Run(3.1 + 2 + 40);
        Assert.Equal((MatchPhase.Results, null), (_world.Phase, _world.Winner)); // Equal, so a draw.
    }

    [Fact]
    public void Rocks_hurt_the_base_that_they_hit_the_shield_first_and_bigger_ones_more()
    {
        var home = _world.Bases[0];
        home.TakeRock(60);
        Assert.Equal(HomeBase.MaxShield, home.Shield); // Bases are still safe.
        home.Vulnerable = true;
        home.TakeRock(HomeBase.MaxShield + 60);
        Assert.Equal((0, HomeBase.MaxHealth - 60), (home.Shield, home.Health));

        double HurtBy(int size)
        {
            home.Reset();
            home.Vulnerable = true;
            _world.AddRock(new Rock(1, size, home.X - 300, home.Y, 200, 0));
            for (var i = 0; i < 3 / Tick; i++) { home.Vulnerable = true; _world.Step(Tick); }
            return HomeBase.MaxShield - home.Shield;
        }
        var hurt = new[] { HurtBy(0), HurtBy(2) };
        Assert.Equal((90, 30), (hurt[0], hurt[1])); // 9% and 3% of the first shield.
    }

    [Fact]
    public void With_everyone_in_one_team_rocks_attack_the_base_and_the_empty_one_is_safe()
    {
        var world = new World(3200, 1800, new Random(2), Rules with { BaseSafe = 0, Length = 600, RockDamageAlone = 50 });
        var ship = world.AddShip(0)!;
        for (var i = 0; i < 300 / Tick && world.Phase != MatchPhase.Results; i++)
        {
            world.Step(Tick);
            world.Bases[1].TakeDamage(100, ship);
        }
        Assert.Equal((MatchPhase.Results, 1), (world.Phase, world.Winner));
        Assert.Equal(3000, world.Bases[1].Health);
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Mild)]
    [InlineData(Difficulty.Moderate)]
    [InlineData(Difficulty.Tough)]
    [InlineData(Difficulty.Hard)]
    public void Computers_attack_the_other_base(Difficulty difficulty)
    {
        var world = new World(3200, 1800, new Random(3), new MatchRules { BaseSafe = 10 });
        world.SetDifficulty(difficulty);
        world.AddShip(0); // Stays safely at home.
        world.SetComputers(1, 3);
        var hurt = 0.0;
        for (var i = 0; i < 240 / Tick && world.Phase != MatchPhase.Results; i++)
        {
            world.Step(Tick);
            hurt = HomeBase.MaxHealth + HomeBase.MaxShield - world.Bases[0].Health - world.Bases[0].Shield;
        }
        output.WriteLine($"{difficulty}: {hurt} damage, {world.Phase} with {world.PhaseLeft:0} s left");
        Assert.True(hurt > 100, $"{difficulty}: only {hurt} damage");
    }

    [Fact]
    public void The_first_player_after_a_break_starts_a_new_match()
    {
        Run(10);
        _world.RemoveShip(_comet);
        _world.RemoveShip(_meteor);
        Run(1);
        _world.AddShip();
        Assert.Equal((MatchPhase.Opening, 2), (_world.Phase, _world.MatchNumber));
    }
}
