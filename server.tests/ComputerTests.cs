using Asteroids.Server.Game;
using Xunit.Abstractions;

namespace Asteroids.Server.Tests;

public class ComputerTests(ITestOutputHelper output)
{
    private const double Tick = 1.0 / 60;

    private static void Run(World world, double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Tick); i++) world.Step(Tick);
    }

    [Fact]
    public void Computers_fill_the_wanted_places_and_make_room_for_players()
    {
        var world = new World(3200, 1800, new Random(1));
        world.SetComputers(1, 3); // Nobody is playing yet.
        Assert.Empty(world.Ships);

        var player = world.AddShip()!;
        Assert.Equal(3, world.Ships.Count(s => s.Side == 1 && world.IsComputer(s)));
        Assert.False(world.IsComputer(player));

        world.SetComputers(0, 99);
        Assert.Equal((5, 8), (world.Ships.Count(s => s.Side == 0), world.Ships.Count));
        var second = world.AddShip()!;
        Assert.Equal((8, 6), (world.Ships.Count, world.Ships.Count(world.IsComputer)));

        world.RemoveShip(second);
        Assert.Equal(7, world.Ships.Count(world.IsComputer));
        world.SetComputers(0, 0);
        Assert.Equal(3, world.Ships.Count(world.IsComputer));

        world.RemoveShip(player);
        Assert.Empty(world.Ships);
        world.AddShip();
        Assert.Equal(4, world.Ships.Count);
    }

    [Fact]
    public void A_game_full_of_players_has_no_room_for_computers()
    {
        var world = new World(3200, 1800, new Random(1));
        for (var i = 0; i < World.MaxShips; i++) Assert.NotNull(world.AddShip());
        world.SetComputers(0, 2);
        Assert.Equal(0, world.Ships.Count(world.IsComputer));
        Assert.Null(world.AddShip());
    }

    [Fact]
    public void A_player_can_take_the_color_of_a_computer()
    {
        var world = new World(3200, 1800, new Random(1));
        world.SetComputers(1, 1);
        var player = world.AddShip()!;
        var computer = world.Ships.First(world.IsComputer);
        var (mine, its) = (player.Color, computer.Color);
        Assert.True(world.TrySetColor(player, its));
        Assert.Equal((its, mine), (player.Color, computer.Color));
    }

    /// <summary>Lets one computer of each difficulty play alone against rocks and a player who doesn't move.</summary>
    [Fact]
    public void Harder_computers_play_better()
    {
        var results = Enum.GetValues<Difficulty>().Select(difficulty =>
        {
            var (hits, score, deaths) = (0.0, 0, 0);
            for (var seed = 0; seed < 6; seed++)
            {
                var world = new World(3200, 1800, new Random(seed));
                world.SetDifficulty(difficulty);
                world.SetComputers(1, 1);
                var player = world.AddShip(0)!;
                var computer = world.Ships.First(world.IsComputer);
                var (health, alive) = (player.Health, true);
                for (var i = 0; i < 90 / Tick; i++)
                {
                    if (player.InBase) (player.X, player.Y) = (1600, 900); // Or it would sit safely at home.
                    world.Step(Tick);
                    hits += Math.Max(0, health - player.Health);
                    health = player.Health;
                    if (alive && !computer.Alive) deaths++;
                    alive = computer.Alive;
                }
                score += computer.Score;
            }
            output.WriteLine($"{difficulty}: {score / 9.0:0} points and {hits / 9.0:0} damage a minute, destroyed {deaths / 9.0:0.0} times a minute");
            return (hits, score);
        }).ToList();
        Assert.True(results[0].score > 0);
        // Hard ones hunt ships more than rocks, so damage tells them apart better than points do.
        Assert.All(results.Skip(1).Zip(results), pair => Assert.True(pair.First.hits > pair.Second.hits));
        Assert.All(results.Skip(1), r => Assert.True(r.score > results[0].score));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Hard)]
    public void A_damaged_computer_with_coins_flies_home_and_repairs(Difficulty difficulty)
    {
        var world = new World(3200, 1800); // No rocks.
        world.SetDifficulty(difficulty);
        world.SetComputers(1, 1);
        var player = world.AddShip(0)!;
        (player.X, player.Y) = (800, 900); // Safe at home.
        var computer = world.Ships.First(world.IsComputer);
        computer.Hero = Hero.Bulk;
        computer.TakeDamage(70);
        computer.Coins = 30;
        Run(world, 25);
        Assert.Equal((100, 12), (computer.Health, computer.Coins)); // 18 coins for 70 health.
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Mild)]
    [InlineData(Difficulty.Moderate)]
    [InlineData(Difficulty.Tough)]
    [InlineData(Difficulty.Hard)]
    public void Computers_on_different_teams_fight_when_they_meet(Difficulty difficulty)
    {
        var longest = 0.0;
        for (var seed = 0; seed < 4; seed++)
        {
            var world = new World(3200, 1800, new Random(seed));
            world.SetDifficulty(difficulty);
            world.SetComputers(0, 1);
            world.SetComputers(1, 1);
            world.AddShip(0);
            var pair = world.Ships.Where(world.IsComputer).ToList();
            var quiet = 0.0; // Seconds side by side without a shot at each other.
            for (var i = 0; i < 180 / Tick; i++)
            {
                world.Step(Tick);
                var dx = WrapMath.Delta(pair[0].X, pair[1].X, world.Width);
                var dy = WrapMath.Delta(pair[0].Y, pair[1].Y, world.Height);
                var near = pair.All(s => s is { Alive: true, InBase: false }) && dx * dx + dy * dy < 300 * 300;
                bool ShootsAt(Ship ship, double x, double y) =>
                    ship.Input.Fire && Math.Abs(WrapMath.Delta(ship.Angle, Math.Atan2(y, x), 2 * Math.PI)) < 0.5;
                quiet = near && !ShootsAt(pair[0], dx, dy) && !ShootsAt(pair[1], -dx, -dy) ? quiet + Tick : 0;
                longest = Math.Max(longest, quiet);
            }
        }
        Assert.True(longest < 7, $"{longest:0.0} seconds without a shot");
    }

    [Theory]
    [InlineData(Difficulty.Easy, false)]
    [InlineData(Difficulty.Moderate, true)]
    public void Better_ones_heal_a_badly_damaged_base(Difficulty difficulty, bool heals)
    {
        var world = new World(3200, 1800, new Random(1), new MatchRules { Opening = 0.1, BaseSafe = 0 });
        world.SetDifficulty(difficulty);
        world.SetComputers(1, 1);
        world.AddShip(0);
        for (var i = 0; i < 30; i++) world.Step(1.0 / 60);
        var home = world.Bases[1];
        home.TakeDamage(HomeBase.MaxShield + 2000);
        world.Ships.First(world.IsComputer).Coins = 140; // Not enough to go shopping for anything else.
        var most = 0.0;
        for (var i = 0; i < 40 * 60; i++) { world.Step(1.0 / 60); most = Math.Max(most, home.Healing); }
        Assert.Equal(heals, most > 0);
    }
}
