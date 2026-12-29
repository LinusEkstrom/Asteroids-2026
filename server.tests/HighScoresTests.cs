using Asteroids.Server.Game;

namespace Asteroids.Server.Tests;

public sealed class HighScoresTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("asteroids-test").FullName;
    private string File_ => Path.Combine(_folder, "new folder", "scores.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static HighScore Run(int score, string name = "Ann") =>
        new(name, 0, score, 0, WorldSize.Small, Difficulty.Easy, new DateTime(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc), "BCDF", 1, 1);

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
        game.Leave(bo);
        Assert.Equal([("Bo", 300)], scores.List().Select(s => (s.Name, s.Score)));

        Advance(1.2); // The match ends.
        game.Leave(ann); // During the results.
        Assert.Equal([("Ann", 500), ("Bo", 300)], scores.List().Select(s => (s.Name, s.Score)));
        Assert.Equal((WorldSize.Medium, (Difficulty?)Difficulty.Hard, game.ScoreId, 1), (scores.List()[0].Size, scores.List()[0].Difficulty, scores.List()[0].Game, scores.List()[0].Match));
    }
}
