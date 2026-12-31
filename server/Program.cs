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
var scoresFile = builder.Configuration["HighScores"] ?? HighScores.DefaultFile;
builder.Services.AddSingleton(services => new HighScores(scoresFile, services.GetRequiredService<ILogger<HighScores>>()));
// Beside the high scores.
builder.Services.AddSingleton(services => new HeroStatistics(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(scoresFile))!, "heroes.json"), services.GetRequiredService<ILogger<HeroStatistics>>()));
builder.Services.AddSingleton<Lobby>();
builder.Services.AddSingleton(new VisitorLimits());
// "OwnerPassword" lets the owner delete high scores from another computer. Keep it out of files that others can read.
var ownerPassword = builder.Configuration["OwnerPassword"];
builder.Services.AddSingleton(services => new Owner(ownerPassword, services.GetRequiredService<VisitorLimits>()));
// Set where a hosting service passes on the connections and puts the real address in this header.
var visitorHeader = builder.Configuration["VisitorHeader"];
// Accounts are kept beside the high scores.
var logins = Logins.From(builder.Configuration);
builder.Services.AddLogins(logins, Path.GetDirectoryName(Path.GetFullPath(scoresFile))!, behindProxy: !string.IsNullOrEmpty(visitorHeader));
builder.Services.AddHostedService<GameLoop>();

if (wifi) builder.WebHost.UseUrls("http://*:3000");

var app = builder.Build();
// A browser that stops answering, for example because its network broke, loses its place to a computer ship within about 12 seconds.
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(4), KeepAliveTimeout = TimeSpan.FromSeconds(8) });
app.UseSecurityHeaders();
app.UseLogins(logins);
// An address that is easy to say. The old one, /privacy.html, still works, because Google and Facebook may have it.
app.UseWhen(context => context.Request.Path.Value?.TrimEnd('/') == "/privacy-policy", page => page.Use((context, next) =>
{
    context.Request.Path = "/privacy.html";
    return next();
}));
app.UseDefaultFiles();
app.UseStaticFiles();

Visitor VisitorOf(HttpContext context) => Visitor.Of(context.Connection.RemoteIpAddress, context.Request.Headers, visitorHeader);
// Tests can shorten it.
var idleLimit = builder.Configuration.GetValue<TimeSpan?>("IdleLimit") ?? PlayerConnection.IdleLimit;

app.MapGet("/games", (HttpContext context, Lobby lobby) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return Results.Json(lobby.List(VisitorOf(context)), Json.Options);
});

// Who is in a game, to choose a team before joining. The code is as secret here as when joining.
app.MapGet("/games/{code}", (string code, HttpContext context, Lobby lobby, VisitorLimits limits) =>
{
    context.Response.Headers.CacheControl = "no-store";
    var visitor = VisitorOf(context);
    IResult Refuse(string refusal) => Results.Json(new { refusal }, Json.Options, statusCode: StatusCodes.Status404NotFound);
    if (!limits.MayTryCode(visitor)) return Refuse("guessing");
    if (lobby.Find(code) is not { } game)
    {
        limits.GuessedWrong(visitor);
        return Refuse("gone");
    }
    return game.HasRemoved(visitor) ? Refuse("removed") : Results.Json(game.Detail(), Json.Options);
});

app.MapGet("/highscores", (HttpContext context, HighScores scores) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return Results.Json(scores.List(), Json.Options);
});

// Totals for each hero, which anyone may see.
app.MapGet("/heroes", (HttpContext context, HeroStatistics heroes) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return Results.Json(heroes.List(), Json.Options);
});

app.MapDeleteScore(VisitorOf);
app.MapAccounts(logins, VisitorOf);

// "?game=" joins a game, "?tutorial=1" teaches one player, "?together=1" joins an open game on level 1, "?find=1" any game that waits for players, and otherwise a new one is made.
app.Map("/ws", async (HttpContext context, Lobby lobby, VisitorLimits limits, IHostApplicationLifetime lifetime) =>
{
    // Browsers let any website open a WebSocket to this computer, so only accept our own page.
    if (!context.WebSockets.IsWebSocketRequest || !Visitor.IsOnOurPage(context.Request))
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    var visitor = VisitorOf(context);
    if (!limits.TryEnter(visitor))
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        return;
    }
    try { await Welcome(context, visitor, lobby, limits, lifetime.ApplicationStopping); }
    finally { limits.Leave(visitor); }
});

async Task Welcome(HttpContext context, Visitor visitor, Lobby lobby, VisitorLimits limits, CancellationToken stopping)
{
    // States are text that hardly changes, so they shrink a lot. On this computer that would only cost time.
    using var socket = await context.WebSockets.AcceptWebSocketAsync(new WebSocketAcceptContext { DangerousEnableCompression = visitor != Visitor.Here });
    int? Number(string key) => int.TryParse(context.Request.Query[key], out var number) ? number : null;
    var name = Lobby.CleanName(context.Request.Query["name"]);
    var tab = context.Request.Query["tab"].ToString() is { Length: >= 16 and <= 64 } secret ? secret : null;
    // Somebody who has just picked a team doesn't want to end up in the other one.
    var fresh = Number("fresh") == 1;
    string? refusal = null;
    (RunningGame Game, Player Player)? place = null;
    if (RudeNames.IsRude(name)) refusal = "name";
    else if (context.Request.Query["game"].ToString() is { Length: > 0 } code)
    {
        if (!limits.MayTryCode(visitor)) refusal = "guessing";
        else if (lobby.Find(code) is not { } game)
        {
            limits.GuessedWrong(visitor);
            refusal = "gone";
        }
        else if (game.HasRemoved(visitor)) refusal = "removed";
        else if (game.Join(Number("team"), name, visitor, context.Request.Query["host"], tab, fresh) is not { } player) refusal = fresh ? "team" : "full";
        else place = (game, player);
    }
    else
    {
        var options = GameOptions.From(Number("size"), Number("teamSize"), Number("level"), Number("computers"), Number("listed"));
        place = Number("tutorial") == 1 ? lobby.CreateTutorial(name, visitor, tab)
            : Number("together") == 1 ? lobby.PlayTogether(name, visitor, tab)
            : Number("find") == 1 ? lobby.FindOrCreate(options, name, visitor, tab) : lobby.Create(options, name, visitor, tab);
        if (place is null) refusal = "busy";
    }

    if (place is var (joined, me))
    {
        me.Account = LoginRequests.AccountIdOf(context, logins);
        await PlayerConnection.RunAsync(socket, joined, me, visitor.AtHome ? null : idleLimit, stopping);
    }
    else
    {
        using var soon = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        soon.CancelAfter(PlayerConnection.Goodbye);
        try { await socket.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.PolicyViolation, refusal, soon.Token); }
        catch (Exception e) when (e is OperationCanceledException or System.Net.WebSockets.WebSocketException) { }
    }
}

app.Lifetime.ApplicationStarted.Register(() =>
{
    if (!string.IsNullOrWhiteSpace(ownerPassword) && !app.Services.GetRequiredService<Owner>().HasPassword)
        app.Logger.LogWarning("OwnerPassword is shorter than {Shortest} characters, so it isn't used.", Owner.ShortestPassword);
    foreach (var name in logins.HalfSet) app.Logger.LogWarning("Logging in with {Name} is off, because only one of its settings, the Id or the Secret, is there.", name);
    app.Logger.LogInformation("Asteroids is running. Open {Url} on this computer. Press Ctrl+C to stop.", wifi ? "http://localhost:3000" : string.Join(", ", app.Urls));
    if (!wifi) return;

    var addresses = LocalNetwork.Addresses();
    if (addresses.Count == 0) app.Logger.LogWarning("This computer doesn't seem to be on a network, so nobody else can join.");
    foreach (var address in addresses) app.Logger.LogInformation("Others on the same network open http://{Address}:3000", address);
});

app.Run();
