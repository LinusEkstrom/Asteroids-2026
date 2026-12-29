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

public sealed record ShipState(int Id, int Color, double X, double Y, double Angle, bool Thrust, bool Brake,
    double Health, double Shield, double RespawnIn, bool Protected);

public sealed record InputMessage(bool Left, bool Right, bool Thrust, bool Brake);

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static byte[] Write<T>(T message) => JsonSerializer.SerializeToUtf8Bytes(message, Options);
}
