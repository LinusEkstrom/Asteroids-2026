using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

/// <summary>Reloading the page closes the connection, and then the same browser tab joins again.</summary>
public class ReloadTests
{
    private const string Tab = "tab of Ann";
    private static readonly GameOptions Two = new(WorldSize.Small, 2, Difficulty.Easy);
    private readonly Accounts _accounts = new(null);
    private readonly HighScores _scores = new(null);
    private readonly Lobby _lobby;

    public ReloadTests() => _lobby = new(new MatchRules { Waiting = 0, Opening = 0.2, Length = 20, Results = 1 }, new ServerAddress(null), _scores, accounts: _accounts);

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds * RunningGame.TickRate); i++) _lobby.Advance();
    }

    /// <summary>The number of the match that a player was last told about.</summary>
    private static int MatchOf(Player player)
    {
        JsonElement state = default;
        while (player.Outbox.Reader.TryRead(out var message)) state = JsonDocument.Parse(message).RootElement;
        return state.GetProperty("match").GetProperty("number").GetInt32();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Difficulty.Easy)]
    public void Playing_alone_the_match_goes_on_where_it_was(Difficulty? computers)
    {
        var (game, ann) = _lobby.Create(Two with { Computers = computers }, "Ann", tab: Tab)!.Value;
        Run(5);
        var match = MatchOf(ann);
        (ann.Ship.Score, ann.Ship.Coins) = (70, 300);
        var place = (ann.Ship.X, ann.Ship.Y);
        game.Leave(ann);
        Run(3);
        Assert.Empty(_lobby.List());

        var back = game.Join(null, "Ann", tab: Tab)!;
        Assert.Same(ann.Ship, back.Ship);
        Assert.Equal((70, 300, place), (back.Ship.Score, back.Ship.Coins, (back.Ship.X, back.Ship.Y)));
        Run(0.1);
        Assert.Equal(match, MatchOf(back));
        Assert.Equal(computers is null ? 1 : 4, game.Detail().Ships.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Difficulty.Easy)]
    public void Playing_with_others_the_same_ship_comes_back(Difficulty? computers)
    {
        var (game, ann) = _lobby.Create(Two with { Computers = computers }, "Ann", tab: Tab)!.Value;
        var bo = game.Join(null, "Bo")!;
        Run(1);
        (ann.Ship.Score, ann.Ship.Coins) = (70, 300);
        game.Leave(ann);
        Run(1);
        var cleo = game.Join(ann.Ship.Side, "Cleo")!;
        Assert.NotSame(ann.Ship, cleo.Ship); // There is another place.
        var back = game.Join(null, "Ann", tab: Tab)!;
        Assert.Same(ann.Ship, back.Ship);
        Assert.Equal(("Ann", false), (back.Ship.Name, back.Ship.TakenOver));
        Assert.True(back.Ship.Score >= 70 && back.Ship.Coins >= 300);
        Assert.Equal(computers is null ? 3 : 4, game.Detail().Ships.Count);
        Assert.Equal(3, game.Detail().Ships.Count(s => !s.Computer));
    }

    [Fact]
    public void Two_who_reload_at_the_same_time_both_get_their_ships_back()
    {
        var (game, ann) = _lobby.Create(Two, "Ann", tab: Tab)!.Value;
        var bo = game.Join(null, "Bo", tab: "tab of Bo")!;
        Run(5);
        var match = MatchOf(ann);
        game.Leave(ann);
        game.Leave(bo);
        var annBack = game.Join(null, "Ann", tab: Tab)!;
        var boBack = game.Join(null, "Bo", tab: "tab of Bo")!;
        Assert.Same(ann.Ship, annBack.Ship);
        Assert.Same(bo.Ship, boBack.Ship);
        Run(0.1);
        Assert.Equal(match, MatchOf(annBack));
        Assert.Equal(2, game.Detail().Ships.Count(s => !s.Computer));
    }

    [Fact]
    public void A_friend_who_joins_meanwhile_comes_into_the_same_match()
    {
        var (game, ann) = _lobby.Create(Two, "Ann", tab: Tab)!.Value;
        Run(5);
        var match = MatchOf(ann);
        game.Leave(ann);
        var bo = game.Join(null, "Bo")!;
        Assert.NotSame(ann.Ship, bo.Ship);
        Run(0.1);
        Assert.Equal(match, MatchOf(bo));
        Assert.Same(ann.Ship, game.Join(null, "Ann", tab: Tab)!.Ship);
    }

    [Fact]
    public void A_ship_is_not_kept_for_ever_or_for_somebody_who_was_removed_or_when_another_has_it()
    {
        var (game, ann) = _lobby.Create(Two with { TeamSize = 1 }, "Ann")!.Value;
        var bo = game.Join(null, "Bo", tab: "tab of Bo")!;
        Run(1);
        bo.Ship.Score = 70;
        game.Leave(bo);
        var cleo = game.Join(null, "Cleo")!;
        Assert.Same(bo.Ship, cleo.Ship);
        Assert.Null(game.Join(null, "Bo", tab: "tab of Bo"));
        game.Leave(cleo);

        bo = game.Join(null, "Bo", tab: "tab of Bo")!;
        bo.Ship.Score = 70;
        game.Leave(bo);
        Run(Lobby.KeepEmptySeconds + 1);
        bo.Ship.Score = 70;
        bo = game.Join(null, "Bo", tab: "tab of Bo")!;
        Assert.Equal(0, bo.Ship.Score); // Like anyone who takes over from a computer.

        bo.Ship.Score = 70;
        game.Remove(ann, bo.Ship.Id);
        game.Leave(bo);
        Assert.Equal(0, game.Join(null, "Bo", tab: "tab of Bo")!.Ship.Score);
    }

    [Fact]
    public void Scores_and_statistics_count_everything_once()
    {
        var (game, ann) = _lobby.Create(Two, "Ann", tab: Tab)!.Value;
        var id = ann.Account = _accounts.LogIn("google", "111").Id;
        Run(1);
        for (var score = 100; score <= 200; score += 100)
        {
            ann.Ship.Score = score;
            game.Leave(ann);
            Assert.Equal(score, Assert.Single(_scores.List()).Score);
            Assert.Equal((1, (long)score), _accounts.Find(id)!.Statistics is { } left ? (left.Matches, left.Score) : default);
            ann = game.Join(null, "Ann", tab: Tab)!;
            ann.Account = id;
            Assert.Empty(_scores.List());
        }
        ann.Ship.Score = 5000;
        Run(20);
        var final = ann.Ship.Score;
        Assert.Equal(final, Assert.Single(_scores.List()).Score);
        game.Leave(ann); // During the results.
        ann = game.Join(null, "Ann", tab: Tab)!;
        ann.Account = id;
        Assert.Equal(final, Assert.Single(_scores.List()).Score);
        Assert.Equal((1, 1, (long)final), _accounts.Find(id)!.Statistics is { } s ? (s.Matches, s.Won + s.Lost + s.Drawn, s.Score) : default);
    }
}
