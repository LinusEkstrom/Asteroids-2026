using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server;

// Everything sent over the WebSocket is JSON, with enums as numbers. client/src/protocol.ts describes the same messages.

public sealed record WelcomeMessage(int Id, double Width, double Height, int TickRate, IReadOnlyList<BaseState> Bases, IReadOnlyList<int> Prices)
{
    public string Type => "welcome";
}

public sealed record BaseState(int Side, double X, double Y, double Radius);

public sealed record StateMessage(long Tick, int Wave, IReadOnlyList<int> Computers, Difficulty Difficulty, IReadOnlyList<ShipState> Ships,
    IReadOnlyList<ShotState> Shots, IReadOnlyList<BeamState> Beams, IReadOnlyList<RockState> Rocks, IReadOnlyList<PickupState> Pickups)
{
    public string Type => "state";
}

public sealed record ShipState(int Id, int Color, int Level, double X, double Y, double Angle, bool Thrust, bool Brake,
    double Health, double MaxHealth, double Shield, double RespawnIn, double ProtectedFor,
    int Score, int Coins, Weapon Weapon, IReadOnlyList<int> Ammunition,
    int Side, bool InBase, bool CanShop, IEnumerable<int> Owned, bool Computer);

/// <summary>Vx and Vy are units per second, and Age is in seconds.</summary>
public sealed record ShotState(ShotKind Kind, int Color, double X, double Y, double Vx, double Vy, double Age);

public sealed record BeamState(int Color, double X, double Y, double Angle, double Length, double Age);

/// <summary>Value is what a coin is worth, or how much shield or health the pickup gives.</summary>
public sealed record PickupState(int Id, PickupKind Kind, int Value, double X, double Y, double Vx, double Vy, double Age);

/// <summary>Size goes from 0, huge, to 3, tiny.</summary>
public sealed record RockState(int Id, int Size, double X, double Y, double Vx, double Vy, double Age, double Health);

/// <summary>From the browser. Type "input" holds the pressed controls, "settings" the wanted color,
/// "weapon" the wanted weapon, "team" the team to change to, "buy" something to buy in the base, "ship" the level of an owned ship to change to,
/// and "computers" how many computer ships a team should have, how good they are, or both.</summary>
public sealed record ClientMessage(string? Type, bool Left, bool Right, bool Thrust, bool Brake, bool Fire, int? Color, int? Level, int? Weapon, int? Item, int? Team, int? Count, int? Difficulty);

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static byte[] Write<T>(T message) => JsonSerializer.SerializeToUtf8Bytes(message, Options);
}
