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
        Assert.Equal((4, 8), (world.WantedComputers[0], world.Ships.Count));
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
        Assert.True(results[1].hits > results[0].hits && results[2].hits > results[1].hits);
        Assert.True(results[1].score > results[0].score && results[2].score > results[0].score);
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
        computer.TakeDamage(70);
        computer.Coins = 30;
        Run(world, 25);
        Assert.Equal((100, 5), (computer.Health, computer.Coins));
    }
}
