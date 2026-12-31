using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class TutorialTests
{
    private readonly Lobby _lobby = new(new MatchRules { Waiting = 10 }, new ServerAddress(null), new HighScores(null));
    private static readonly Visitor Party = new("1.2.3.4", false);

    private static (World World, Ship Ship) Start()
    {
        var world = new World(World.TutorialWidth, World.TutorialHeight, new Random(3), World.TutorialRules);
        world.TeachPlayer();
        var ship = world.AddShip()!;
        world.Step(1 / 60.0);
        return (world, ship);
    }

    private static bool RunUntil(World world, Func<bool> reached, double seconds, Action? each = null)
    {
        for (var i = 0; i < seconds * 60 && !reached(); i++)
        {
            each?.Invoke();
            world.Step(1 / 60.0);
        }
        return reached();
    }

    /// <summary>Flies and shoots like somebody who follows the arrow.</summary>
    private static void Follow(World world, Ship ship)
    {
        ship.Input = default;
        if (world.Tutorial == TutorialStep.Shop && ship.CanShop) world.Buy(ship, ShopItem.HomingMissile);
        if (world.TutorialTarget is not { } to) return;
        var (dx, dy) = (WrapMath.Delta(ship.X, to.X, world.Width), WrapMath.Delta(ship.Y, to.Y, world.Height));
        var shoots = world.Rocks.Count > 0 || world.Monsters.Count > 0 || world.Tutorial == TutorialStep.Base;
        ship.Input = new(false, false, Thrust: !shoots || Math.Sqrt(dx * dx + dy * dy) > 300, Fire: shoots, Aim: Math.Atan2(dy, dx), Push: 0.4);
    }

    [Fact]
    public void Following_the_arrow_leads_through_all_steps_without_losing()
    {
        var (world, ship) = Start();
        Assert.Single(world.Bases);
        var seen = new List<TutorialStep>();
        Assert.True(RunUntil(world, () => world.Tutorial == TutorialStep.Done, 300, () =>
        {
            if (!seen.Contains(world.Tutorial!.Value)) seen.Add(world.Tutorial.Value);
            Follow(world, ship);
        }), $"Stuck in {world.Tutorial}");
        Assert.Equal(Enum.GetValues<TutorialStep>().SkipLast(1), seen);
        Assert.Equal(0, ship.Deaths);
        Assert.Equal(MatchPhase.Playing, world.Phase);
    }

    [Fact]
    public void Every_step_can_be_skipped_and_waits_for_a_player_who_does_nothing()
    {
        var (world, ship) = Start();
        for (var step = TutorialStep.Gold; step < TutorialStep.Done; step++)
        {
            Assert.Equal(step, world.Tutorial);
            if (step is not (TutorialStep.Stop or TutorialStep.Moth)) Assert.False(RunUntil(world, () => world.Tutorial != step, 60));
            world.SkipStep(step + 1); // A late message does nothing.
            Assert.Equal(step, world.Tutorial);
            world.SkipStep(step);
            world.Step(1 / 60.0);
            if (step == TutorialStep.Moth) Assert.Equal(2, world.Bases.Count);
        }
        Assert.Equal(TutorialStep.Done, world.Tutorial);
        Assert.True(ship.Alive);
        Assert.Equal(5, ship.Ammunition[(int)Weapon.HomingMissile]);
    }

    [Fact]
    public void Nothing_destroys_the_ship_but_hits_hurt_when_the_shield_is_gone()
    {
        var (world, ship) = Start();
        ship.TakeDamage(1000);
        Assert.Equal(ship.MaxHealth / 4, ship.Health);
        Assert.True(ship.Alive);
        ship.Heal(1000);
        ship.TakeDamage(20);
        world.Step(1 / 60.0);
        Assert.Equal(Ship.MaxShield, ship.Shield);
    }

    [Fact]
    public void A_whole_party_on_one_network_can_learn_at_the_same_time_and_then_play_together()
    {
        var tutorials = Enumerable.Range(0, 20).Select(_ => _lobby.CreateTutorial("", Party)!.Value).ToList();
        Assert.Empty(_lobby.List());
        Assert.Null(tutorials[0].Game.Join(null, "")); // They are for one.
        var first = _lobby.PlayTogether("Ann", Party)!.Value.Game;
        for (var i = 0; i < 60 * 15; i++) _lobby.Advance(); // It has started now.
        for (var i = 1; i < 8; i++) Assert.Same(first, _lobby.PlayTogether("", Party)!.Value.Game);
        Assert.NotSame(first, _lobby.PlayTogether("", Party)!.Value.Game);
    }

    [Fact]
    public void Leaving_a_tutorial_adds_nothing_to_the_high_scores()
    {
        var scores = new HighScores(null);
        var lobby = new Lobby(new MatchRules(), new ServerAddress(null), scores);
        var (game, player) = lobby.CreateTutorial("Ann")!.Value;
        player.Ship.Score = 500;
        game.Leave(player);
        Assert.Empty(scores.List());
    }
}
