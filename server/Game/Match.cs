namespace Asteroids.Server.Game;

/// <summary>In the opening everyone waits and shops in the base, and in the results the game stands still.</summary>
public enum MatchPhase { Opening, Playing, Results }

/// <summary>What makes a match short or long, and a base weak or strong. Times are in seconds, counted from the end of the opening.</summary>
public sealed record MatchRules
{
    /// <summary>In the waiting room of a new game, so that others can join before the first match. 0 starts at once.</summary>
    public double Waiting { get; init; } = 30;

    public double Opening { get; init; } = 15;
    public int StartCoins { get; init; } = 30;

    /// <summary>Until bases can be damaged, so that a match can't be lost before it has begun.</summary>
    public double BaseSafe { get; init; } = 120;
    /// <summary>After this, shield and healing for bases can't be bought, so that attacks count for good.</summary>
    public double BaseSalesEnd { get; init; } = 12 * 60;
    /// <summary>When the time is up, the base in the best shape wins.</summary>
    public double Length { get; init; } = 15 * 60;
    /// <summary>From when swarms of glow moths hide in large rocks.</summary>
    public double Moths { get; init; } = 60;
    /// <summary>From when a coin ray glides around.</summary>
    public double Ray { get; init; } = 4 * 60;
    /// <summary>When the neutral space station is there, and how long after it was destroyed the next one is. The warning comes 30 seconds before.</summary>
    public double Station { get; init; } = 3 * 60;
    public double StationAgain { get; init; } = 5 * 60;
    /// <summary>When the Star Kraken wakes up, and when it comes back if it was beaten. The warning comes 30 seconds before.</summary>
    public double Kraken { get; init; } = 7 * 60;
    public double KrakenAgain { get; init; } = 12 * 60;

    /// <summary>When the Gravity Gulper wakes up. The warning comes 30 seconds before. Early, so that it has time to grow.</summary>
    public double Gulper { get; init; } = 5 * 60;

    public double Results { get; init; } = 20;

    /// <summary>What a rock does to a base that it hits: this many times what it does to a ship.</summary>
    public double RockDamage { get; init; } = 1.5;
    /// <summary>The same when everyone is in one team, and rocks are the only danger.</summary>
    public double RockDamageAlone { get; init; } = 3;
}
