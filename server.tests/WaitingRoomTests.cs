using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class WaitingRoomTests
{
    private static readonly GameOptions Two = new(WorldSize.Small, 2, Difficulty.Easy);
    private readonly Lobby _lobby = new(new MatchRules { Waiting = 10 }, new ServerAddress(null), new HighScores(null));

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds * RunningGame.TickRate); i++) _lobby.Advance();
    }

    private int? StartsIn => _lobby.List().Single().StartsIn;

    /// <summary>The newest state that a player was sent.</summary>
    private static JsonElement StateFor(Player player)
    {
        JsonElement state = default;
        while (player.Outbox.Reader.TryRead(out var message)) state = JsonDocument.Parse(message).RootElement;
        return state;
    }

    /// <summary>For each team its players, and how many computer ships it has.</summary>
    private static string Teams(Player player)
    {
        var ships = StateFor(player).GetProperty("ships").EnumerateArray().ToList();
        return string.Join(" / ", new[] { 0, 1 }.Select(side =>
        {
            var team = ships.Where(s => s.GetProperty("side").GetInt32() == side).ToList();
            var computers = team.Count(s => s.GetProperty("computer").GetBoolean());
            return string.Join(" ", team.Where(s => !s.GetProperty("computer").GetBoolean()).Select(s => s.GetProperty("name").GetString()).Append($"+{computers}"));
        }));
    }

    [Fact]
    public void A_new_game_is_listed_while_it_waits_and_then_starts_by_itself_for_everyone()
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        Assert.Equal(10, StartsIn);
        Run(6);
        Assert.Equal(4, StartsIn);
        var bo = game.Join(null, "Bo")!;
        Run(3.9);
        foreach (var player in new[] { ann, bo })
        {
            var state = StateFor(player);
            Assert.Equal((0, 15.0), (state.GetProperty("tick").GetInt64(), state.GetProperty("match").GetProperty("left").GetDouble()));
            Assert.Equal(ann.Ship.Id, state.GetProperty("room").GetProperty("host").GetInt32());
        }
        Run(1.1);
        Assert.Null(StartsIn);
        Assert.Equal(14, StateFor(bo).GetProperty("match").GetProperty("left").GetDouble(), 0.11);
    }

    [Fact]
    public void Only_the_first_player_can_start_early_and_passes_that_on_when_leaving()
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        var bo = game.Join(null, "Bo")!;
        game.StartNow(bo);
        Assert.NotNull(StartsIn);
        game.Leave(ann);
        Assert.Equal("Bo", _lobby.List()[0].Host);
        game.StartNow(bo);
        Assert.Null(StartsIn);
    }

    [Fact]
    public void The_match_starts_when_players_have_all_places()
    {
        var game = _lobby.Create(Two with { TeamSize = 1 }, "Ann")!.Value.Game;
        Assert.NotNull(StartsIn);
        Assert.NotNull(game.Join(0, "Bo"));
        Assert.Null(StartsIn);
        Assert.Null(game.Join(null, "Cleo"));
    }

    [Theory]
    [InlineData(0)] // In the waiting room,
    [InlineData(30)] // and in the middle of a match.
    public void Players_take_the_places_of_computers_and_give_them_back(double after)
    {
        var (game, ann) = _lobby.Create(Two, "Ann")!.Value;
        Run(after + 0.1);
        Assert.Equal("Ann +1 / +2", Teams(ann));

        var bo = game.Join(null, "Bo")!; // The team with the fewest players.
        Run(0.1);
        Assert.Equal("Ann +1 / Bo +1", Teams(ann));

        game.ChangeTeam(bo, 0);
        Run(0.1);
        Assert.Equal("Ann Bo +0 / +2", Teams(ann));

        var cleo = game.Join(0, "Cleo")!; // That team is full now.
        game.ChangeTeam(cleo, 0);
        Run(0.1);
        Assert.Equal("Ann Bo +0 / Cleo +1", Teams(ann));

        game.Leave(bo);
        Run(0.1);
        Assert.Equal("Ann +1 / Cleo +1", Teams(ann));

        game.SetComputers(null);
        Run(0.1);
        Assert.Equal("Ann +0 / Cleo +0", Teams(ann));
        Assert.Null(_lobby.List()[0].Computers);
    }

    [Fact]
    public void Finding_a_game_joins_one_that_waits_or_makes_a_new_one()
    {
        var (first, _) = _lobby.FindOrCreate(Two, "Ann")!.Value;
        Assert.Same(first, _lobby.FindOrCreate(Two, "Bo")!.Value.Game);
        Run(11); // It has started.
        var (second, _) = _lobby.FindOrCreate(Two, "Cleo")!.Value;
        Assert.NotSame(first, second);
    }
}
