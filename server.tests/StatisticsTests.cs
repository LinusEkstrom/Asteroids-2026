using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public sealed class StatisticsTests
{
    private readonly Accounts _accounts = new(null);
    private readonly HighScores _scores = new(null);
    private readonly HeroStatistics _heroes = new(null);
    private readonly Lobby _lobby;
    private readonly RunningGame _game;
    private readonly Player _ann;
    private readonly string _id;

    public StatisticsTests()
    {
        _lobby = new(new MatchRules { Waiting = 0, Opening = 0.2, Length = 1, Results = 0.5 }, new ServerAddress(null), _scores, accounts: _accounts, heroes: _heroes);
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

    private int Compared(bool computer) => _heroes.List().Where(h => h.Computer == computer).Sum(h => h.Matches);

    [Fact]
    public void Heroes_are_compared_by_ships_that_stayed_and_did_something()
    {
        var bo = _game.Join(null, "Bo")!; // Stands still.
        Advance(0.5);
        (_ann.Ship.Score, _ann.Ship.DamageDone, _ann.Ship.BaseDamage) = (500, 80, 30);
        Advance(0.9);
        var ann = Assert.Single(_heroes.List(), h => !h.Computer);
        Assert.Equal((_ann.Ship.Hero, Difficulty.Hard, 1, 500L, 500, 30.0), (ann.Hero, ann.Difficulty, ann.Matches, ann.Score, ann.Best, ann.BaseDamage));

        Advance(1.0); // The next match has been going for a while.
        _game.Leave(bo); // A computer goes on with this ship.
        (_ann.Ship.Score, bo.Ship.Score) = (0, 700);
        var before = Compared(computer: true);
        Assert.True(bo.Ship.TakenOver);
        Advance(1.0);
        Assert.Equal(1, Compared(computer: false));
        Assert.DoesNotContain(_heroes.List(), h => h.Best == 700);
        Assert.True(Compared(computer: true) >= before);
    }

    [Fact]
    public void Somebody_who_joins_late_is_not_compared()
    {
        Advance(0.9);
        var bo = _game.Join(null, "Bo")!;
        bo.Ship.Score = 300;
        Advance(0.6);
        Assert.Equal(0, Compared(computer: false));
    }

    [Fact]
    public void Hero_totals_survive_a_restart()
    {
        var folder = Directory.CreateTempSubdirectory("asteroids-test").FullName;
        try
        {
            var file = Path.Combine(folder, "heroes.json");
            var result = new MatchResult(MatchOutcome.Won, 100, 2, 1, 50.4, 60, Difficulty.Easy, Hero.Magda, 20, 7, 1, 90);
            new HeroStatistics(file).Add([(result, false), (result with { Score = 300, Outcome = MatchOutcome.Lost }, false), (result, true)]);
            var again = new HeroStatistics(file);
            again.Add([(result, false)]);
            Assert.Equal(new HeroTotals(Hero.Magda, Difficulty.Easy, false, 3, 2, 1, 0, 500, 300, 6, 3, 150, 60, 21, 3, 270, 180), Assert.Single(new HeroStatistics(file).List(), h => !h.Computer));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void Latest_matches_are_kept_and_coming_back_adds_to_the_same_one()
    {
        var result = new MatchResult(MatchOutcome.Left, 100, 1, 0, 10, 30, Difficulty.Easy, Hero.Vega, Rocks: 2);
        var all = new PlayerStatistics().With(result).With(result with { Outcome = MatchOutcome.Won, Score = 50 }, again: true);
        Assert.Equal((MatchOutcome.Won, 150, 4), Assert.Single(all.Recent!).Result is var r ? (r.Outcome, r.Score, r.Rocks) : default);
        Assert.Equal((1, 1, 150L), Assert.Single(all.ByHero!) is var h ? (h.Matches, h.Won, h.Score) : default);
        for (var i = 0; i < 40; i++) all = all.With(result with { Score = i });
        Assert.Equal((PlayerStatistics.MostRecent, 39), (all.Recent!.Count, all.Recent[0].Result.Score));
        Assert.Equal(41, all.ByHero![0].Matches);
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
