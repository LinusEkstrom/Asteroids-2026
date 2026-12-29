using System.Net.WebSockets;
using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>Carries messages between one browser and the game until either side disconnects.</summary>
public static class PlayerConnection
{
    private const int MaxMessageBytes = 1024;

    public static async Task RunAsync(WebSocket socket, RunningGame game, Player player, CancellationToken stopping)
    {
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var sending = SendAsync(socket, player, ended.Token);
        var receiving = ReceiveAsync(socket, player, game, ended.Token);
        try
        {
            await Task.WhenAny(sending, receiving);
        }
        finally
        {
            game.Leave(player);
            ended.Cancel();
            await Task.WhenAll(Quietly(sending), Quietly(receiving));
        }
    }

    private static async Task SendAsync(WebSocket socket, Player player, CancellationToken token)
    {
        await foreach (var message in player.Outbox.Reader.ReadAllAsync(token))
            await socket.SendAsync(message, WebSocketMessageType.Text, endOfMessage: true, token);
    }

    private static async Task ReceiveAsync(WebSocket socket, Player player, RunningGame game, CancellationToken token)
    {
        var buffer = new byte[MaxMessageBytes];
        while (true)
        {
            var length = 0;
            ValueWebSocketReceiveResult part;
            do
            {
                if (length == buffer.Length) return; // Far larger than any real message: disconnect.
                part = await socket.ReceiveAsync(buffer.AsMemory(length), token);
                if (part.MessageType == WebSocketMessageType.Close) return;
                length += part.Count;
            } while (!part.EndOfMessage);

            var message = JsonSerializer.Deserialize<ClientMessage>(buffer.AsSpan(0, length), Json.Options);
            if (message?.Type == "input")
                game.SetInput(player, new ShipInput(message.Left, message.Right, message.Thrust, message.Brake, message.Fire));
            else if (message is { Type: "settings", Color: { } color })
                game.SetColor(player, color);
            else if (message is { Type: "name", Name: { } name })
                game.SetName(player, Lobby.CleanName(name));
            else if (message is { Type: "hero", Hero: { } hero })
                game.SetHero(player, (Hero)hero);
            else if (message?.Type == "skill")
                game.UseSkill(player, big: message.Item == 1);
            else if (message is { Type: "team", Team: { } team })
                game.ChangeTeam(player, team);
            else if (message?.Type == "computers")
                game.SetComputers(message.Difficulty is { } wanted ? (Difficulty)Math.Clamp(wanted, 0, 2) : null);
            else if (message?.Type == "start")
                game.StartNow(player);
            else if (message is { Type: "buy", Item: { } item })
                game.Buy(player, (ShopItem)item);
            else if (message is { Type: "use", Item: { } kind })
                game.UseSaved(player, (PickupKind)kind);
            else if (message?.Type == "ready")
                game.SetReady(player);
            else if (message is { Type: "ship", Level: { } level })
                game.SwitchShip(player, level);
            else if (message is { Type: "weapon", Weapon: { } weapon })
                game.SelectWeapon(player, (Weapon)weapon);
        }
    }

    // Closed tabs, lost networks and nonsense messages all end a connection. None of them is a server error.
    private static async Task Quietly(Task task)
    {
        try { await task; }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException or JsonException or IOException) { }
    }
}
