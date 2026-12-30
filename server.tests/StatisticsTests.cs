using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public sealed class StatisticsTests
{
    private readonly Accounts _accounts = new(null);
    private readonly HighScores _scores = new(null);
    private readonly Lobby _lobby;
    private readonly RunningGame _game;
    private readonly Player _ann;
    private readonly string _id;

    public StatisticsTests()
    {
        _lobby = new(new MatchRules { Waiting = 0, Opening = 0.2, Length = 1, Results = 0.5 }, new ServerAddress(null), _scores, accounts: _accounts);
        (_game, _ann) = _lobby.Create(new(WorldSize.Small, 2, Difficulty.Hard), "Ann")!.Value;
        _id = _accounts.LogIn("google", "111").Id;
        _ann.Account = _id;
    }

    private void Advance(double seconds) { for (var i = 0; i < seconds * RunningGame.TickRate; i++) _lobby.Advance(); }
    private PlayerStatistics? Of(string id) => _accounts.Find(id)!.Statistics;

    [Fact]
    public void A_match_counts_once_when_it_ends()
    {
        Advance(0.5);
        _ann.Ship.Score = 500;
        Advance(0.9);
        _game.Leave(_ann); // During the results.
        var counted = Of(_id)!;
        Assert.Equal((1, 0, 500L), (counted.Matches, counted.Matches - counted.Won - counted.Lost - counted.Drawn, counted.Score));
        Assert.Equal(1, counted.Seconds);
        Assert.Equal([0, 0, 500], counted.Best!);
        Assert.Equal(1, counted.Heroes![(int)_ann.Ship.Hero]);
        var score = Assert.Single(_scores.List());
        Assert.Equal(("google", null), (score.Provider, score.Account));
        Assert.True(_scores.Remove(score)); // As the page sends it.
    }

    [Fact]
    public void Leaving_counts_but_not_before_the_match_begins_and_coming_back_is_the_same_match()
    {
        var bo = _game.Join(null, "Bo")!;
        bo.Account = _accounts.LogIn("google", "222").Id;
        _game.Leave(bo);
        Assert.Null(Of(bo.Account));

        Advance(0.5);
        var id = bo.Account;
        bo = _game.Join(null, "Bo")!;
        bo.Account = id;
        bo.Ship.Score = 30;
        _game.Leave(bo);
        Assert.Equal((1, 0, 30L), Of(id) is { } left ? (left.Matches, left.Won + left.Lost + left.Drawn, left.Score) : default);

        bo = _game.Join(null, "Bo")!;
        bo.Account = id;
        bo.Ship.Score = 40;
        Advance(0.9);
        Assert.Equal((1, 1, 70L), Of(id) is { } ended ? (ended.Matches, ended.Won + ended.Lost + ended.Drawn, ended.Score) : default);
    }

    [Fact]
    public void Two_windows_of_one_player_count_once_and_the_next_match_counts_again()
    {
        var other = _game.Join(null, "Ann too")!;
        other.Account = _id;
        Advance(1.4);
        Assert.Equal((1, 1), Of(_id) is { } s ? (s.Matches, s.Won + s.Lost + s.Drawn) : default);
        Advance(1.6);
        Assert.Equal(2, Of(_id)!.Matches);
    }

    [Fact]
    public void Without_an_account_or_after_deleting_it_nothing_is_kept()
    {
        var bo = _game.Join(null, "Bo")!;
        Advance(0.5);
        (_ann.Ship.Score, bo.Ship.Score) = (500, 300);
        _accounts.Delete(_id);
        Advance(0.9);
        Assert.Null(_accounts.Find(_id));
        Assert.Equal([("Ann", null), ("Bo", null)], _scores.List().Select(s => (s.Name, s.Provider)));
    }
}
