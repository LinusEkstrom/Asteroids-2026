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
builder.Services.AddSingleton<GameHost>();
builder.Services.AddHostedService(services => services.GetRequiredService<GameHost>());

if (wifi) builder.WebHost.UseUrls("http://*:3000");

var app = builder.Build();
app.UseWebSockets();
app.UseDefaultFiles();
app.UseStaticFiles();

app.Map("/ws", async (HttpContext context, GameHost game, IHostApplicationLifetime lifetime) =>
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
    await PlayerConnection.RunAsync(socket, game, int.TryParse(context.Request.Query["team"], out var team) ? team : null, lifetime.ApplicationStopping);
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
