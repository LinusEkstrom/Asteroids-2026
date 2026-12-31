using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Primitives;

namespace Asteroids.Server;

/// <summary>Who is at the other end of a connection.</summary>
/// <param name="Key">The same for everyone who comes from one address.</param>
/// <param name="AtHome">Whether it is this computer or the network at home, and not the internet.</param>
public sealed record Visitor(string Key, bool AtHome)
{
    public static readonly Visitor Here = new("here", true);

    // Tunnels and proxies add at least one of these.
    private static readonly string[] Forwarding = ["CF-Connecting-IP", "CF-Ray", "X-Forwarded-For", "X-Forwarded-Host", "X-Real-IP", "Forwarded"];

    /// <summary>
    /// A Cloudflare tunnel runs on this computer, so all its visitors seem to come from here, and a header has the real address.
    /// Anyone could send that header, so it only counts when the connection does come from this computer.
    /// </summary>
    /// <param name="trusted">
    /// The header in which a hosting service gives the real address, or null at home.
    /// It counts wherever the connection comes from, so only name one that visitors can't send past the service. Nobody is at home then.
    /// </param>
    public static Visitor Of(IPAddress? address, IHeaderDictionary headers, string? trusted = null)
    {
        if (!string.IsNullOrEmpty(trusted)) return Named(headers[trusted]) ?? new("unknown", false);
        address = Plain(address ?? IPAddress.None);
        if (!Forwarding.Any(headers.ContainsKey)) return new(KeyOf(address), IsAtHome(address));
        if (!IPAddress.IsLoopback(address)) return new(KeyOf(address), false);
        return Named(headers["CF-Connecting-IP"]) ?? new("tunnel", false);
    }

    /// <summary>The visitor from the internet with the address in a header, or null if there isn't exactly one.</summary>
    private static Visitor? Named(StringValues header) =>
        header is [{ } real] && IPAddress.TryParse(real, out var address) && !IPAddress.IsLoopback(address = Plain(address)) ? new(KeyOf(address), false) : null;

    private static IPAddress Plain(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    /// <summary>Browsers say which page a request comes from. Any website can send some here, so check it before doing something.</summary>
    public static bool IsOnOurPage(HttpRequest request) =>
        Uri.TryCreate(request.Headers.Origin, UriKind.Absolute, out var origin) && origin.Authority == request.Host.Value;

    /// <summary>One IPv6 connection has a whole range of addresses, so only the first half counts.</summary>
    private static string KeyOf(IPAddress address) => IPAddress.IsLoopback(address) ? Here.Key
        : address.AddressFamily == AddressFamily.InterNetworkV6 ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8)) : address.ToString();

    private static bool IsAtHome(IPAddress address)
    {
        if (IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal) return true;
        return address.AddressFamily == AddressFamily.InterNetwork && address.GetAddressBytes() is [10, ..] or [172, >= 16 and < 32, ..] or [192, 168, ..] or [169, 254, ..];
    }
}

/// <summary>Keeps one visitor from taking all the room. Visitors at home are trusted more.</summary>
public sealed class VisitorLimits(TimeProvider? time = null)
{
    /// <summary>Connections at the same time, for each address. Everyone at a party can share one.</summary>
    public const int Connections = 40;
    /// <summary>Connections from the internet at the same time, for everyone together.</summary>
    public const int AllConnections = 100;
    /// <summary>For each address, new games in a minute.</summary>
    public const int NewGames = 5;
    /// <summary>For each address, new tutorials in a minute.</summary>
    public const int NewTutorials = 40;
    /// <summary>For each address, games that it made and that someone plays.</summary>
    public const int GamesAtOnce = 5;
    /// <summary>For each address, links in a minute that lead nowhere.</summary>
    public const int WrongCodes = 10;
    /// <summary>For each address, wrong passwords in a minute.</summary>
    public const int WrongPasswords = 5;
    /// <summary>For each address, saved settings in a minute.</summary>
    public const int Saves = 60;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, int> _connections = [];
    private readonly Dictionary<(string Key, string What), Queue<DateTimeOffset>> _recent = [];
    private int _away;

    /// <summary>Counts a connection, or returns false when there are too many. Each one that got in must Leave.</summary>
    public bool TryEnter(Visitor visitor)
    {
        lock (_lock)
        {
            var open = _connections.GetValueOrDefault(visitor.Key);
            if (open >= Connections || !visitor.AtHome && _away >= AllConnections) return false;
            _connections[visitor.Key] = open + 1;
            if (!visitor.AtHome) _away++;
            return true;
        }
    }

    public void Leave(Visitor visitor)
    {
        lock (_lock)
        {
            if (--_connections[visitor.Key] == 0) _connections.Remove(visitor.Key);
            if (!visitor.AtHome) _away--;
        }
    }

    /// <summary>Counts a new game, or returns false when this visitor has made too many just now.</summary>
    public bool TryMakeGame(Visitor visitor) => visitor.AtHome || Count(visitor, "game", NewGames);

    public bool TryMakeTutorial(Visitor visitor) => visitor.AtHome || Count(visitor, "tutorial", NewTutorials);

    /// <summary>Counts a code that no game has.</summary>
    public void GuessedWrong(Visitor visitor)
    {
        if (!visitor.AtHome) Count(visitor, "code", WrongCodes);
    }

    public bool MayTryCode(Visitor visitor)
    {
        lock (_lock) return visitor.AtHome || Recent((visitor.Key, "code")) < WrongCodes;
    }

    /// <summary>Counts a wrong password. At home too, because not everyone there is the owner.</summary>
    public void WrongPassword(Visitor visitor) => Count(visitor, "password", WrongPasswords);

    public bool MayTryPassword(Visitor visitor)
    {
        lock (_lock) return Recent((visitor.Key, "password")) < WrongPasswords;
    }

    /// <summary>Counts settings that a player with an account saves, or returns false when it was too often.</summary>
    public bool TrySave(Visitor visitor) => Count(visitor, "save", Saves);

    private bool Count(Visitor visitor, string what, int most)
    {
        lock (_lock)
        {
            foreach (var key in _recent.Keys.ToList()) Recent(key);
            if (Recent((visitor.Key, what)) >= most) return false;
            if (!_recent.TryGetValue((visitor.Key, what), out var times)) _recent[(visitor.Key, what)] = times = [];
            times.Enqueue(_time.GetUtcNow());
            return true;
        }
    }

    /// <summary>How often it happened in the last minute. Forgets what is older.</summary>
    private int Recent((string, string) key)
    {
        if (!_recent.TryGetValue(key, out var times)) return 0;
        while (times.TryPeek(out var first) && _time.GetUtcNow() - first >= Window) times.Dequeue();
        if (times.Count == 0) _recent.Remove(key);
        return times.Count;
    }
}

/// <summary>Lets through a steady number of messages a second, and short bursts of twice as many.</summary>
public sealed class MessageLimit(TimeProvider? time = null)
{
    public const int PerSecond = 100;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private double _left = 2 * PerSecond;
    private long _last = (time ?? TimeProvider.System).GetTimestamp();

    public bool Allows()
    {
        var now = _time.GetTimestamp();
        _left = Math.Min(2 * PerSecond, _left + _time.GetElapsedTime(_last, now).TotalSeconds * PerSecond);
        _last = now;
        return --_left >= 0;
    }
}
