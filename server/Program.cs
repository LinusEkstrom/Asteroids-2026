using Asteroids.Server.Game;
using Asteroids.Server;

// A published copy has the web page next to the program; "dotnet run" uses the project folder.
var programFolder = AppContext.BaseDirectory;
// Only this computer can reach the game, unless it is started with --wifi.
var wifi = args.Contains("--wifi");
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = [.. args.Where(a => a != "--wifi")],
    ContentRootPath = Directory.Exists(Path.Combine(programFolder, "wwwroot")) ? programFolder : null,
});
// Numbers under "Match" in appsettings.json change the rules.
builder.Services.AddSingleton(builder.Configuration.GetSection("Match").Get<MatchRules>() ?? new MatchRules());
builder.Services.AddSingleton(new ServerAddress(wifi && LocalNetwork.Addresses() is [var first, ..] ? $"http://{first}:3000" : null));
// "HighScores" in appsettings.json can name another file.
builder.Services.AddSingleton(services => new HighScores(builder.Configuration["HighScores"] ?? HighScores.DefaultFile, services.GetRequiredService<ILogger<HighScores>>()));
builder.Services.AddSingleton<Lobby>();
builder.Services.AddHostedService<GameLoop>();

if (wifi) builder.WebHost.UseUrls("http://*:3000");

var app = builder.Build();
app.UseWebSockets();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/games", (HttpContext context, Lobby lobby) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return Results.Json(lobby.List(), Json.Options);
});

app.MapGet("/highscores", (HttpContext context, HighScores scores) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return Results.Json(scores.List(), Json.Options);
});

// "?game=" joins a game, "?find=1" any game that waits for players, and otherwise a new one is made.
app.Map("/ws", async (HttpContext context, Lobby lobby, IHostApplicationLifetime lifetime) =>
{
    // Browsers let any website open a WebSocket to this computer, so only accept our own page.
    var sameSite = Uri.TryCreate(context.Request.Headers.Origin, UriKind.Absolute, out var origin)
        && origin.Authority == context.Request.Host.Value;
    if (!context.WebSockets.IsWebSocketRequest || !sameSite)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    int? Number(string key) => int.TryParse(context.Request.Query[key], out var number) ? number : null;
    var name = Lobby.CleanName(context.Request.Query["name"]);
    string? refusal = null;
    (RunningGame Game, Player Player)? place = null;
    if (context.Request.Query["game"].ToString() is { Length: > 0 } code)
    {
        if (lobby.Find(code) is not { } game) refusal = "gone";
        else if (game.Join(Number("team"), name) is not { } player) refusal = "full";
        else place = (game, player);
    }
    else
    {
        var options = GameOptions.From(Number("size"), Number("teamSize"), Number("computers"));
        place = Number("find") == 1 ? lobby.FindOrCreate(options, name) : lobby.Create(options, name);
        if (place is null) refusal = "busy";
    }

    if (place is var (joined, me)) await PlayerConnection.RunAsync(socket, joined, me, lifetime.ApplicationStopping);
    else await socket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.PolicyViolation, refusal, lifetime.ApplicationStopping);
});

app.Lifetime.ApplicationStarted.Register(() =>
{
    app.Logger.LogInformation("Asteroids is running. Open {Url} on this computer. Press Ctrl+C to stop.", wifi ? "http://localhost:3000" : string.Join(", ", app.Urls));
    if (!wifi) return;

    var addresses = LocalNetwork.Addresses();
    if (addresses.Count == 0) app.Logger.LogWarning("This computer doesn't seem to be on a network, so nobody else can join.");
    foreach (var address in addresses) app.Logger.LogInformation("Others on the same network open http://{Address}:3000", address);
});

app.Run();
