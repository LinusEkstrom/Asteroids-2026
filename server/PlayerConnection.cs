using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json;
using Asteroids.Server.Game;

namespace Asteroids.Server;

/// <summary>Carries messages between one browser and the game until either side disconnects.</summary>
public static class PlayerConnection
{
    private const int MaxMessageBytes = 1024;

    /// <summary>A player from the internet who does nothing for this long makes room for others.</summary>
    public static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(5);
    /// <summary>How long to wait for a browser when saying goodbye.</summary>
    public static readonly TimeSpan Goodbye = TimeSpan.FromSeconds(2);

    /// <param name="idleLimit">Null lets a player do nothing for as long as they like.</param>
    public static async Task RunAsync(WebSocket socket, RunningGame game, Player player, TimeSpan? idleLimit, CancellationToken stopping)
    {
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var sending = SendAsync(socket, player, ended.Token);
        var activity = new Activity();
        var receiving = ReceiveAsync(socket, player, game, activity, ended.Token);
        var idle = WaitUntilIdleAsync(activity, idleLimit, ended.Token);
        try
        {
            var first = await Task.WhenAny(sending, receiving, idle, player.Removed.Task);
            var reason = first == player.Removed.Task ? await player.Removed.Task : first == idle ? "idle" : first == receiving && receiving.IsCompletedSuccessfully ? await receiving : null;
            activity.Over = true;
            game.Leave(player);
            if (reason is not null) await CloseAsync(socket, player, sending, receiving, reason);
        }
        finally
        {
            ended.Cancel();
            await Task.WhenAll(Quietly(sending), Quietly(receiving), Quietly(idle));
        }
    }

    /// <summary>Says why the connection ends, so that the page doesn't just connect again.</summary>
    private static async Task CloseAsync(WebSocket socket, Player player, Task sending, Task receiving, string reason)
    {
        // Two sends at once aren't allowed, so the last states go first.
        player.Outbox.Writer.TryComplete();
        await Task.WhenAny(sending, Task.Delay(Goodbye));
        if (!sending.IsCompletedSuccessfully) return;
        using var soon = new CancellationTokenSource(Goodbye);
        await Quietly(socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, reason, soon.Token));
        // The reason can get lost if the connection is cut before the browser has read it, so wait for the answer.
        await Task.WhenAny(receiving, Task.Delay(Goodbye));
        if (receiving.IsCompleted) await Quietly(DrainAsync(socket, soon.Token));
    }

    private static async Task DrainAsync(WebSocket socket, CancellationToken token)
    {
        var ignored = new byte[MaxMessageBytes];
        while (socket.State == WebSocketState.CloseSent && (await socket.ReceiveAsync(ignored.AsMemory(), token)).MessageType != WebSocketMessageType.Close) { }
    }

    private sealed class Activity
    {
        public long Last = Stopwatch.GetTimestamp();
        /// <summary>The player has left the game, and somebody else can have the ship now.</summary>
        public volatile bool Over;
    }

    private static async Task WaitUntilIdleAsync(Activity activity, TimeSpan? limit, CancellationToken token)
    {
        if (limit is not { } most)
        {
            await Task.Delay(Timeout.Infinite, token);
            return;
        }
        while (most - Stopwatch.GetElapsedTime(Volatile.Read(ref activity.Last)) is { Ticks: > 0 } left) await Task.Delay(left + TimeSpan.FromMilliseconds(20), token);
    }

    private static async Task SendAsync(WebSocket socket, Player player, CancellationToken token)
    {
        // The first message can hold a key, and secrets don't belong in compressed data that others can influence.
        var flags = WebSocketMessageFlags.EndOfMessage | WebSocketMessageFlags.DisableCompression;
        await foreach (var message in player.Outbox.Reader.ReadAllAsync(token))
        {
            await socket.SendAsync(message, WebSocketMessageType.Text, flags, token);
            flags = WebSocketMessageFlags.EndOfMessage;
        }
    }

    /// <summary>Handles messages until the browser leaves. Returns why to disconnect it, or null when it left by itself.</summary>
    private static async Task<string?> ReceiveAsync(WebSocket socket, Player player, RunningGame game, Activity activity, CancellationToken token)
    {
        var limit = new MessageLimit();
        var buffer = new byte[MaxMessageBytes];
        while (true)
        {
            var length = 0;
            ValueWebSocketReceiveResult part;
            do
            {
                if (length == buffer.Length) return "nonsense"; // Far larger than any real message: disconnect.
                part = await socket.ReceiveAsync(buffer.AsMemory(length), token);
                if (!limit.Allows()) return "fast"; // Parts count too, because they can be empty.
                if (part.MessageType == WebSocketMessageType.Close) return null;
                length += part.Count;
            } while (!part.EndOfMessage);

            if (activity.Over) continue;
            var message = JsonSerializer.Deserialize<ClientMessage>(buffer.AsSpan(0, length), Json.Options);
            if (message is { Type: "ping", Item: { } ping })
            {
                // The page sends these by itself, so they don't show that anyone is there.
                player.Outbox.Writer.TryWrite(Json.Write(new PongMessage(ping)));
                continue;
            }
            Volatile.Write(ref activity.Last, Stopwatch.GetTimestamp());
            if (message?.Type == "input")
                game.SetInput(player, ShipInput.From(message.Left, message.Right, message.Thrust, message.Brake, message.Fire, message.Aim, message.Push));
            else if (message?.Type == "settings")
            {
                if (message.Color is { } color) game.SetColor(player, color);
                if (message.Help is { } help) game.SetHelp(player, (HelpLevel)help);
            }
            else if (message is { Type: "name", Name: { } name })
            {
                var clean = Lobby.CleanName(name);
                if (RudeNames.IsRude(clean)) player.Outbox.Writer.TryWrite(Json.Write(new NameRefusedMessage()));
                else game.SetName(player, clean);
            }
            else if (message is { Type: "hero", Hero: { } hero })
                game.SetHero(player, (Hero)hero);
            else if (message?.Type == "skill")
                game.UseSkill(player, big: message.Item == 1);
            else if (message is { Type: "team", Team: { } team })
                game.ChangeTeam(player, team);
            else if (message is { Type: "computers", Item: { } wanted })
                game.SetComputers(player, wanted == 1);
            else if (message is { Type: "level", Level: { } level })
                game.SetDifficulty(player, Levels.Of(level));
            else if (message is { Type: "remove", Ship: { } ship })
                game.Remove(player, ship);
            else if (message?.Type == "start")
                game.StartNow(player);
            else if (message is { Type: "buy", Item: { } item })
                game.Buy(player, (ShopItem)item);
            else if (message is { Type: "use", Item: { } kind })
                game.UseSaved(player, (PickupKind)kind);
            else if (message is { Type: "skip", Item: { } step })
                game.SkipStep((TutorialStep)step);
            else if (message?.Type == "logout")
                player.Account = null;
            else if (message?.Type == "ready")
                game.SetReady(player);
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
