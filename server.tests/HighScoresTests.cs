using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public sealed class HighScoresTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("asteroids-test").FullName;
    private string File_ => Path.Combine(_folder, "new folder", "scores.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static HighScore Run(int score, string name = "Ann", Difficulty? difficulty = Difficulty.Easy) =>
        new(name, 0, score, 0, WorldSize.Small, difficulty, new DateTime(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc), "BCDF", 1, 1);

    [Fact]
    public void The_ten_best_are_kept_in_order_and_after_a_restart()
    {
        var scores = new HighScores(File_);
        foreach (var score in new[] { 50, 0, 120, 10, 20, 30, 40, 60, 70, 80, 90, 100, 5 }) scores.Add(Run(score));
        scores.Add(Run(120, "Bo")); // Equal, but later.
        int[] expected = [120, 120, 100, 90, 80, 70, 60, 50, 40, 30];
        Assert.Equal(expected, scores.List().Select(s => s.Score));
        Assert.Equal(["Ann", "Bo"], scores.List().Take(2).Select(s => s.Name));
        Assert.Equal(scores.List(), new HighScores(File_).List());
    }

    [Fact]
    public void Each_difficulty_has_its_own_ten_best()
    {
        var scores = new HighScores(File_);
        for (var i = 1; i <= 12; i++)
        {
            scores.Add(Run(1000 + i, difficulty: Difficulty.Easy));
            scores.Add(Run(i, difficulty: Difficulty.Hard));
        }
        scores.Add(Run(500, difficulty: Difficulty.Moderate));
        scores.Add(Run(1011, "Bo", difficulty: null)); // Without computer ships it counts as easy.
        void Check(HighScores all)
        {
            int[] Of(Difficulty difficulty) => [.. all.List().Where(s => s.ListedAs() == difficulty).Select(s => s.Score)];
            Assert.Equal([1012, 1011, 1011, 1010, 1009, 1008, 1007, 1006, 1005, 1004], Of(Difficulty.Easy));
            Assert.Equal([500], Of(Difficulty.Moderate));
            Assert.Equal([12, 11, 10, 9, 8, 7, 6, 5, 4, 3], Of(Difficulty.Hard));
        }
        Check(scores);
        Check(new HighScores(File_));
        Assert.True(scores.Remove(Run(1011, "Bo", difficulty: null)));
        Assert.Equal(20, new HighScores(File_).List().Count);
    }

    [Fact]
    public void Scores_from_before_there_were_five_levels_keep_their_difficulty()
    {
        const string old = """{"name":"Ann","color":0,"score":90,"kills":1,"size":0,"difficulty":NUMBER,"when":"2026-12-29T00:00:00Z","game":"BCDF","match":1,"ship":1}""";
        Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
        File.WriteAllText(File_, $"[{string.Join(",", new[] { "0", "1", "2", "null" }.Select(n => old.Replace("NUMBER", n)))}]");
        Assert.Equal([Difficulty.Easy, null, Difficulty.Moderate, Difficulty.Hard], new HighScores(File_).List().Select(s => s.Difficulty));

        foreach (var d in Enum.GetValues<Difficulty>()) Assert.Equal(d, JsonSerializer.Deserialize<Difficulty>(Json.Write(d), Json.Options));
        Assert.Equal("1", System.Text.Encoding.UTF8.GetString(Json.Write(Difficulty.Moderate)));
        // The best scores in an account are a list by the same numbers.
        PlayerStatistics saved = new(Best: [10, 20, 30]);
        Assert.Equal([10, 20, 30, 40], saved.With(new(MatchOutcome.Won, 40, 0, 0, 0, 60, Difficulty.Mild, Hero.Vega)).Best!);
    }

    [Theory]
    [InlineData(Difficulty.Easy, Difficulty.Hard, Difficulty.Easy)]
    [InlineData(Difficulty.Hard, Difficulty.Moderate, Difficulty.Moderate)]
    [InlineData(Difficulty.Hard, Difficulty.Mild, Difficulty.Mild)]
    [InlineData(null, Difficulty.Hard, Difficulty.Easy)]
    [InlineData(Difficulty.Hard, null, Difficulty.Easy)]
    public void The_easiest_computer_ships_of_the_match_decide_the_list(Difficulty? before, Difficulty? after, Difficulty expected)
    {
        var scores = new HighScores(null);
        var lobby = new Lobby(new MatchRules { Waiting = 0, Opening = 0.1, Length = 1, Results = 0.5 }, new ServerAddress(null), scores);
        var (game, ann) = lobby.Create(new(WorldSize.Small, 2, before ?? Difficulty.Hard, Computers: before is not null), "Ann")!.Value;
        void Advance(double seconds) { for (var i = 0; i < seconds * RunningGame.TickRate; i++) lobby.Advance(); }

        Advance(0.5);
        ann.Ship.Score = 500;
        game.SetComputers(ann, after is not null);
        if (after is { } wanted) game.SetDifficulty(ann, wanted);
        Advance(0.8); // The match ends.
        Assert.Equal(expected, Assert.Single(scores.List()).Difficulty);

        Advance(0.8); // The next match only knows the new setting.
        ann.Ship.Score = 400;
        Advance(0.8);
        Assert.Equal(after ?? Difficulty.Easy, scores.List().Single(s => s.Match == 2).Difficulty);
    }

    [Fact]
    public void Scores_from_before_the_hero_was_kept_are_still_read_and_can_be_deleted()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
        File.WriteAllText(File_, """[{"name":"Ann","color":0,"score":90,"kills":1,"size":0,"difficulty":0,"when":"2026-12-29T00:00:00Z","game":"BCDF","match":1,"ship":1}]""");
        var scores = new HighScores(File_);
        scores.Add(Run(80, "Bo") with { Hero = Hero.Magda });
        Hero?[] expected = [null, Hero.Magda];
        Assert.Equal(expected, new HighScores(File_).List().Select(s => s.Hero));
        Assert.True(scores.Remove(scores.List()[0]));
        Assert.True(scores.Remove(scores.List()[0]));
        Assert.Empty(new HighScores(File_).List());
    }

    [Fact]
    public void A_broken_file_is_put_aside_and_does_not_stop_the_game()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
        File.WriteAllText(File_, "[{oops");
        var scores = new HighScores(File_);
        Assert.Empty(scores.List());
        scores.Add(Run(10));
        Assert.Single(new HighScores(File_).List());
        Assert.Equal("[{oops", File.ReadAllText(File_ + ".broken"));
    }

    [Fact]
    public void Players_are_scored_once_for_each_match_whether_it_ends_or_they_leave_and_computers_never()
    {
        var scores = new HighScores(null);
        var lobby = new Lobby(new MatchRules { Waiting = 0, Opening = 0.1, Length = 1, Results = 1 }, new ServerAddress(null), scores);
        var (game, ann) = lobby.Create(new(WorldSize.Medium, 2, Difficulty.Hard), "Ann")!.Value;
        var bo = game.Join(null, "Bo")!;
        void Advance(double seconds) { for (var i = 0; i < seconds * RunningGame.TickRate; i++) lobby.Advance(); }

        Advance(0.2);
        (ann.Ship.Score, bo.Ship.Score) = (500, 300);
        (ann.Ship.Hero, bo.Ship.Hero) = (Hero.Wilma, Hero.Flint);
        game.Leave(bo);
        Assert.Equal([("Bo", 300)], scores.List().Select(s => (s.Name, s.Score)));

        Advance(1.2); // The match ends.
        game.Leave(ann); // During the results.
        Assert.Equal([("Ann", 500), ("Bo", 300)], scores.List().Select(s => (s.Name, s.Score)));
        Assert.Equal([Hero.Wilma, Hero.Flint], scores.List().Select(s => s.Hero!.Value));
        Assert.Equal((WorldSize.Medium, (Difficulty?)Difficulty.Hard, game.ScoreId, 1), (scores.List()[0].Size, scores.List()[0].Difficulty, scores.List()[0].Game, scores.List()[0].Match));
    }
}
