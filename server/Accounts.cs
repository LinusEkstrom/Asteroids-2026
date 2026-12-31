using System.Security.Cryptography;
using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>What a new game was like the last time. Computers is 1 with computer ships and 0 without, Level goes from 1 to 5, and Listed is 1 when anyone may join.
/// Before there were five levels, Level was missing and Computers went from 1, easy, to 3, hard. The page understands both.</summary>
public sealed record SavedNewGame(int Size, int TeamSize, int Computers, int Listed, int? Level = null);

/// <summary>Volumes from 0 to 1, and which music.</summary>
public sealed record SavedSound(double Music, double Effects, int Track);

/// <summary>What the game remembers for a player who logs in. Null means that nothing is saved.</summary>
public sealed record PlayerSettings(string? Name = null, int? Color = null, int? Hero = null, SavedNewGame? NewGame = null, SavedSound? Sound = null, int? Help = null)
{
    /// <summary>These settings with what is new in others.</summary>
    public PlayerSettings With(PlayerSettings change) =>
        new(change.Name ?? Name, change.Color ?? Color, change.Hero ?? Hero, change.NewGame ?? NewGame, change.Sound ?? Sound, change.Help ?? Help);

    /// <summary>Leaves out whatever makes no sense, or can't be used here, such as a rude name.</summary>
    public PlayerSettings Checked()
    {
        static bool IsPart(double value) => value is >= 0 and <= 1;
        var name = Name is null ? null : Lobby.CleanName(Name);
        return new(
            name is not null && RudeNames.IsRude(name) ? null : name,
            Color is >= 0 and < World.MaxShips ? Color : null,
            Hero >= 0 && Hero < HeroClass.Count ? Hero : null,
            NewGame is { Size: >= 0 and <= 2, TeamSize: >= 1 and <= World.MaxShips / 2, Computers: >= 0 and <= 3, Listed: 0 or 1, Level: null or >= 1 and <= 5 } ? NewGame : null,
            Sound is { Track: >= 0 and < 100 } && IsPart(Sound.Music) && IsPart(Sound.Effects) ? Sound : null,
            Help is { } help && Enum.IsDefined((HelpLevel)help) ? Help : null);
    }
}

/// <summary>Somebody who has logged in.</summary>
/// <param name="Id">Our own, and random, so that a deleted account doesn't come back to life in another browser.</param>
/// <param name="Provider">"google" or "facebook".</param>
/// <param name="User">Who that is there. It is a number, and the only thing about the person that is kept.</param>
/// <param name="Statistics">Null until the first match.</param>
public sealed record Account(string Id, string Provider, string User, PlayerSettings Settings, PlayerStatistics? Statistics = null);

/// <summary>Everybody who has logged in, in a file.</summary>
/// <param name="file">Null keeps them in memory only.</param>
public sealed class Accounts(string? file, ILogger<Accounts>? logger = null)
{
    private readonly Lock _lock = new();
    private readonly SavedFile<List<Account?>> _saved = new(file, "accounts", logger);
    private Dictionary<string, Account>? _byId;

    private Dictionary<string, Account> All => _byId ??= (_saved.Read() ?? [])
        .Where(a => a is { Id: not null, Provider: not null, User: not null, Settings: not null }).DistinctBy(a => a!.Id).ToDictionary(a => a!.Id, a => a!);

    public Account? Find(string? id)
    {
        lock (_lock) return id is null ? null : All.GetValueOrDefault(id);
    }

    /// <summary>The account of somebody who has just logged in. The first time it is a new one.</summary>
    public Account LogIn(string provider, string user)
    {
        lock (_lock)
        {
            if (All.Values.FirstOrDefault(a => a.Provider == provider && a.User == user) is { } known) return known;
            var account = new Account(RandomNumberGenerator.GetHexString(32), provider, user, new());
            All[account.Id] = account;
            Save();
            return account;
        }
    }

    /// <summary>Saves what is new in these settings, and keeps the rest.</summary>
    public void Remember(string id, PlayerSettings change)
    {
        lock (_lock)
        {
            if (!All.TryGetValue(id, out var account)) return;
            var settings = account.Settings.With(change.Checked());
            if (settings == account.Settings) return;
            All[id] = account with { Settings = settings };
            Save();
        }
    }

    /// <summary>Adds a match to the statistics. Nothing happens when the account has been deleted.</summary>
    /// <param name="again">The player had left this match before and came back, so it is the same one.</param>
    public void Count(string id, MatchResult result, bool again = false)
    {
        lock (_lock)
        {
            if (!All.TryGetValue(id, out var account)) return;
            All[id] = account with { Statistics = (account.Statistics ?? new()).With(result, again) };
            Save();
        }
    }

    public void Delete(string id)
    {
        lock (_lock)
            if (All.Remove(id)) Save();
    }

    private void Save() => _saved.Write([.. All.Values]);
}
