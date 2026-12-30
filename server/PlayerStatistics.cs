using Asteroids.Server.Game;

namespace Asteroids.Server;

public enum MatchOutcome { Won, Lost, Drawn, Left }

/// <summary>What a player did in one match. Seconds is how long they played.</summary>
public sealed record MatchResult(MatchOutcome Outcome, int Score, int Kills, int Deaths, double Damage, double Seconds, Difficulty Difficulty, Hero Hero);

/// <summary>What a player who has logged in did in all matches together. Matches that they left before the end are in Matches, but not in Won, Lost or Drawn.
/// Best has the best score for each difficulty, and Heroes the number of matches with each hero.</summary>
public sealed record PlayerStatistics(int Matches = 0, int Won = 0, int Lost = 0, int Drawn = 0, long Score = 0, int Kills = 0, int Deaths = 0, double Damage = 0, double Seconds = 0,
    IReadOnlyList<int>? Best = null, IReadOnlyList<int>? Heroes = null)
{
    /// <param name="again">The same match as before, which the player had left.</param>
    public PlayerStatistics With(MatchResult result, bool again = false)
    {
        var one = again ? 0 : 1;
        return new(Matches + one,
            Won + (result.Outcome == MatchOutcome.Won ? 1 : 0), Lost + (result.Outcome == MatchOutcome.Lost ? 1 : 0), Drawn + (result.Outcome == MatchOutcome.Drawn ? 1 : 0),
            Score + result.Score, Kills + result.Kills, Deaths + result.Deaths, Math.Round(Damage + result.Damage), Math.Round(Seconds + result.Seconds),
            Changed(Best, (int)result.Difficulty, old => Math.Max(old, result.Score)), Changed(Heroes, (int)result.Hero, old => old + one));
    }

    /// <summary>A copy with another number in one place. It gets longer when there is a new hero.</summary>
    private static int[] Changed(IReadOnlyList<int>? numbers, int at, Func<int, int> change)
    {
        var copy = new int[Math.Max(numbers?.Count ?? 0, at + 1)];
        for (var i = 0; i < numbers?.Count; i++) copy[i] = numbers[i];
        copy[at] = change(copy[at]);
        return copy;
    }
}
