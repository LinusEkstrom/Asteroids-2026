using System.Text.Json;

namespace Asteroids.Server;

// Everything sent over the WebSocket is JSON. client/src/protocol.ts describes the same messages.

public sealed record WelcomeMessage(int Id, double Width, double Height, int TickRate)
{
    public string Type => "welcome";
}

public sealed record StateMessage(long Tick, IReadOnlyList<ShipState> Ships)
{
    public string Type => "state";
}

public sealed record ShipState(int Id, int Color, int Level, double X, double Y, double Angle, bool Thrust, bool Brake,
    double Health, double MaxHealth, double Shield, double RespawnIn, bool Protected);

/// <summary>From the browser. Type "input" holds the pressed controls, and "settings" the wanted color and level.</summary>
public sealed record ClientMessage(string? Type, bool Left, bool Right, bool Thrust, bool Brake, int? Color, int? Level);

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static byte[] Write<T>(T message) => JsonSerializer.SerializeToUtf8Bytes(message, Options);
}
