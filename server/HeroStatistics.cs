using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>Everything that was done with one hero on one difficulty, by players or by computer ships. Matches that a player left are in Matches, but not in Won, Lost or Drawn.</summary>
public sealed record HeroTotals(Hero Hero, Difficulty Difficulty, bool Computer, int Matches = 0, int Won = 0, int Lost = 0, int Drawn = 0, long Score = 0, int Best = 0, int Kills = 0, int Deaths = 0,
    double Damage = 0, double BaseDamage = 0, int Rocks = 0, int Monsters = 0, long Coins = 0, double Seconds = 0)
{
    private HeroTotals With(MatchResult result, bool again) => this with
    {
        Matches = Matches + (again ? 0 : 1),
        Won = Won + (result.Outcome == MatchOutcome.Won ? 1 : 0),
        Lost = Lost + (result.Outcome == MatchOutcome.Lost ? 1 : 0),
        Drawn = Drawn + (result.Outcome == MatchOutcome.Drawn ? 1 : 0),
        Score = Score + result.Score,
        Best = Math.Max(Best, result.Score),
        Kills = Kills + result.Kills,
        Deaths = Deaths + result.Deaths,
        Damage = Math.Round(Damage + result.Damage),
        BaseDamage = Math.Round(BaseDamage + result.BaseDamage),
        Rocks = Rocks + result.Rocks,
        Monsters = Monsters + result.Monsters,
        Coins = Coins + result.Coins,
        Seconds = Math.Round(Seconds + result.Seconds),
    };

    /// <summary>A copy of the list with one more result.</summary>
    /// <param name="again">The same match as before, which the player had left.</param>
    public static HeroTotals[] Add(IReadOnlyList<HeroTotals> all, MatchResult result, bool computer, bool again = false)
    {
        bool Fits(HeroTotals t) => t.Hero == result.Hero && t.Difficulty == result.Difficulty && t.Computer == computer;
        // With another hero than before leaving, it is the first match with this one.
        var old = all.FirstOrDefault(Fits);
        return [.. all.Where(t => !Fits(t)), (old ?? new(result.Hero, result.Difficulty, computer)).With(result, again && old is not null)];
    }
}

/// <summary>How well each hero does, over all matches on this server, to see whether they are balanced. It only has totals, and nothing about who played.</summary>
/// <param name="file">Null keeps them in memory only.</param>
public sealed class HeroStatistics(string? file, ILogger<HeroStatistics>? logger = null)
{
    private readonly Lock _lock = new();
    private readonly SavedFile<List<HeroTotals?>> _saved = new(file, "hero statistics", logger);
    private HeroTotals[]? _all;

    private HeroTotals[] All => _all ??= [.. (_saved.Read() ?? []).OfType<HeroTotals>()];

    public IReadOnlyList<HeroTotals> List()
    {
        lock (_lock) return All;
    }

    /// <summary>Adds the ships of a match that has just ended.</summary>
    public void Add(IReadOnlyCollection<(MatchResult Result, bool Computer)> ships)
    {
        if (ships.Count == 0) return;
        lock (_lock)
        {
            _all = ships.Aggregate(All, (all, ship) => HeroTotals.Add(all, ship.Result, ship.Computer));
            _saved.Write([.. _all]);
        }
    }
}
