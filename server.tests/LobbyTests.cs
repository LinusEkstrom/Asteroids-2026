using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public class LobbyTests
{
    private static readonly GameOptions Plain = new(WorldSize.Small, 4, Difficulty.Easy, Computers: false);
    private readonly Lobby _lobby = new(new MatchRules { Waiting = 0 }, new ServerAddress(null), new HighScores(null));

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds * RunningGame.TickRate); i++) _lobby.Advance();
    }

    [Fact]
    public void Games_run_side_by_side_without_touching_each_other()
    {
        var (first, ann) = _lobby.Create(Plain, "Ann")!.Value;
        var (second, bo) = _lobby.Create(Plain with { Size = WorldSize.Large, TeamSize = 2, Difficulty = Difficulty.Hard, Computers = true }, "Bo")!.Value;
        Assert.NotEqual(first.Code, second.Code);
        Assert.Equal(
            [new(first.Code, "Ann", WorldSize.Small, 1, false, 1, 8, null), new(second.Code, "Bo", WorldSize.Large, 5, true, 1, 4, null)],
            _lobby.List());
        Assert.Equal((0, 0), (ann.Ship.Side, bo.Ship.Side));

        var place = (bo.Ship.X, bo.Ship.Y);
        first.SetInput(ann, new ShipInput(true, false, Thrust: true));
        Run(1);
        Assert.NotEqual(0, ann.Ship.VelocityX);
        Assert.Equal(place, (bo.Ship.X, bo.Ship.Y));
    }

    [Fact]
    public void A_code_finds_the_game_until_everyone_has_been_gone_for_a_while()
    {
        var (game, ann) = _lobby.Create(Plain, "Ann")!.Value;
        Assert.Same(game, _lobby.Find(game.Code.ToLowerInvariant()));
        Assert.Null(_lobby.Find("nope"));

        game.Leave(ann);
        Run(Lobby.KeepEmptySeconds - 1);
        Assert.Empty(_lobby.List());
        var back = _lobby.Find(game.Code)!.Join(null, "Ann")!;
        Run(Lobby.KeepEmptySeconds + 1);
        Assert.Single(_lobby.List());

        game.Leave(back);
        Run(Lobby.KeepEmptySeconds + 1);
        Assert.Null(_lobby.Find(game.Code));
    }

    [Fact]
    public void There_is_a_limit_but_empty_games_make_room()
    {
        var games = Enumerable.Range(0, Lobby.MaxGames).Select(_ => _lobby.Create(Plain, "")!.Value).ToList();
        Assert.Null(_lobby.Create(Plain, ""));
        games[3].Game.Leave(games[3].Player);
        Run(1);
        Assert.NotNull(_lobby.Create(Plain, ""));
    }

    [Fact]
    public void Over_the_internet_only_open_games_are_listed_and_found()
    {
        var away = new Visitor("1.2.3.4", false);
        var lobby = new Lobby(new MatchRules { Waiting = 10 }, new ServerAddress(null), new HighScores(null));
        var closed = lobby.Create(Plain, "Ann")!.Value.Game;
        Assert.Equal(Lobby.CodeLength, closed.Code.Length);
        Assert.Single(lobby.List());
        Assert.Empty(lobby.List(away));
        var open = lobby.Create(Plain with { Listed = true }, "Bo")!.Value.Game;
        Assert.Equal(open.Code, lobby.List(away).Single().Code);
        Assert.Same(open, lobby.FindOrCreate(Plain, "Cleo", away)!.Value.Game);
        Assert.Same(closed, lobby.Find(closed.Code)); // The link still works.
    }

    [Fact]
    public void Someone_from_the_internet_cannot_take_all_games()
    {
        var away = new Visitor("1.2.3.4", false);
        for (var i = 0; i < VisitorLimits.GamesAtOnce; i++) Assert.NotNull(_lobby.Create(Plain, "", away));
        Assert.Null(_lobby.Create(Plain, "", away));
        Assert.NotNull(_lobby.Create(Plain, "", new Visitor("5.6.7.8", false)));
        Assert.NotNull(_lobby.Create(Plain, ""));
    }

    [Fact]
    public void A_full_game_takes_nobody_else()
    {
        var game = _lobby.Create(Plain with { TeamSize = 3, Computers = true }, "")!.Value.Game;
        for (var i = 1; i < 6; i++) Assert.NotNull(game.Join(0, "")); // Those who don't fit in the wanted team get the other one.
        Assert.Null(game.Join(null, ""));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("  Ann \n  Lee ", "Ann Lee")]
    [InlineData("\u202EAnn\u0000\u200B", "Ann")]
    [InlineData("abcdefghijklmnopqrstuvwxyz", "abcdefghijklmnop")]
    [InlineData("🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀", "🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀🚀")]
    public void Nicknames_are_short_and_have_nothing_invisible(string? typed, string shown) => Assert.Equal(shown, Lobby.CleanName(typed));

    [Fact]
    public void Options_that_do_not_exist_become_some_that_do()
    {
        Assert.Equal(new GameOptions(WorldSize.Large, 1, Difficulty.Hard), GameOptions.From(99, -5, 1000, 1000));
        Assert.Equal(new GameOptions(WorldSize.Small, 4, Difficulty.Mild, Computers: false), GameOptions.From(0, 9, 2, 0));
        Assert.Equal(new GameOptions(WorldSize.Small, 2, Difficulty.Easy), GameOptions.From(null, null, null, null));
    }

    [Fact]
    public void The_nickname_reaches_everyone()
    {
        var (_, ann) = _lobby.Create(Plain, "Ann")!.Value;
        Run(0.1);
        Assert.True(ann.Outbox.Reader.TryRead(out var welcome));
        Assert.True(ann.Outbox.Reader.TryRead(out var state));
        Assert.Equal(_lobby.List()[0].Code, JsonDocument.Parse(welcome).RootElement.GetProperty("code").GetString());
        Assert.Equal("Ann", JsonDocument.Parse(state).RootElement.GetProperty("ships")[0].GetProperty("name").GetString());
    }

    [Fact]
    public void Larger_worlds_have_more_rocks()
    {
        static int RocksIn(WorldSize size)
        {
            var (width, height) = WorldSizes.Of(size);
            var world = new World(width, height, new Random(1));
            world.AddShip();
            for (var i = 0; i < 5 * 60; i++) world.Step(1.0 / 60);
            return world.Rocks.Count;
        }
        Assert.Equal((4, 6, 8), (RocksIn(WorldSize.Small), RocksIn(WorldSize.Medium), RocksIn(WorldSize.Large)));
    }
}
