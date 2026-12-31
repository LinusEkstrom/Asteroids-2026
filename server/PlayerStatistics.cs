using Asteroids.Server.Game;

namespace Asteroids.Server;

public enum MatchOutcome { Won, Lost, Drawn, Left }

/// <summary>What a player did in one match. Seconds is how long they played.</summary>
public sealed record MatchResult(MatchOutcome Outcome, int Score, int Kills, int Deaths, double Damage, double Seconds, Difficulty Difficulty, Hero Hero,
    double BaseDamage = 0, int Rocks = 0, int Monsters = 0, int Coins = 0)
{
    /// <summary>Only what came after an earlier moment of the same match.</summary>
    public MatchResult Since(MatchResult before) => this with
    {
        Score = Score - before.Score, Kills = Kills - before.Kills, Deaths = Deaths - before.Deaths, Damage = Damage - before.Damage, Seconds = Seconds - before.Seconds,
        BaseDamage = BaseDamage - before.BaseDamage, Rocks = Rocks - before.Rocks, Monsters = Monsters - before.Monsters, Coins = Coins - before.Coins,
    };
}

/// <summary>One line in the list of a player's latest matches.</summary>
public sealed record PlayedMatch(DateTime When, MatchResult Result);

/// <summary>What a player who has logged in did in all matches together. Matches that they left before the end are in Matches, but not in Won, Lost or Drawn.
/// Best has the best score for each difficulty, by its saved number, and Heroes the number of matches with each hero.
/// ByHero and Recent, with the latest match first, came later, so they can have fewer matches.</summary>
public sealed record PlayerStatistics(int Matches = 0, int Won = 0, int Lost = 0, int Drawn = 0, long Score = 0, int Kills = 0, int Deaths = 0, double Damage = 0, double Seconds = 0,
    IReadOnlyList<int>? Best = null, IReadOnlyList<int>? Heroes = null,
    IReadOnlyList<HeroTotals>? ByHero = null, IReadOnlyList<PlayedMatch>? Recent = null)
{
    public const int MostRecent = 30;

    /// <param name="again">The same match as before, which the player had left.</param>
    public PlayerStatistics With(MatchResult result, bool again = false)
    {
        var one = again ? 0 : 1;
        return new(Matches + one,
            Won + (result.Outcome == MatchOutcome.Won ? 1 : 0), Lost + (result.Outcome == MatchOutcome.Lost ? 1 : 0), Drawn + (result.Outcome == MatchOutcome.Drawn ? 1 : 0),
            Score + result.Score, Kills + result.Kills, Deaths + result.Deaths, Math.Round(Damage + result.Damage), Math.Round(Seconds + result.Seconds),
            Changed(Best, result.Difficulty.SavedNumber(), old => Math.Max(old, result.Score)), Changed(Heroes, (int)result.Hero, old => old + one),
            HeroTotals.Add(ByHero ?? [], result, computer: false, again), Latest(result, again));
    }

    private PlayedMatch[] Latest(MatchResult result, bool again)
    {
        var before = Recent ?? [];
        // The result only has what came after the player returned, so both parts are added up.
        if (again && before is [{ Result: var part }, ..])
        {
            before = [.. before.Skip(1)];
            result = result with
            {
                Score = part.Score + result.Score, Kills = part.Kills + result.Kills, Deaths = part.Deaths + result.Deaths, Damage = part.Damage + result.Damage, Seconds = part.Seconds + result.Seconds,
                BaseDamage = part.BaseDamage + result.BaseDamage, Rocks = part.Rocks + result.Rocks, Monsters = part.Monsters + result.Monsters, Coins = part.Coins + result.Coins,
            };
        }
        return [new(DateTime.UtcNow, result with { Damage = Math.Round(result.Damage), BaseDamage = Math.Round(result.BaseDamage), Seconds = Math.Round(result.Seconds) }), .. before.Take(MostRecent - 1)];
    }

    /// <summary>A copy with another number in one place. It gets longer when there is a new hero or difficulty.</summary>
    private static int[] Changed(IReadOnlyList<int>? numbers, int at, Func<int, int> change)
    {
        var copy = new int[Math.Max(numbers?.Count ?? 0, at + 1)];
        for (var i = 0; i < numbers?.Count; i++) copy[i] = numbers[i];
        copy[at] = change(copy[at]);
        return copy;
    }
}
