using Asteroids.Server;

// A published copy has the web page next to the program; "dotnet run" uses the project folder.
var programFolder = AppContext.BaseDirectory;
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = Directory.Exists(Path.Combine(programFolder, "wwwroot")) ? programFolder : null,
});
builder.Services.AddSingleton<GameHost>();
builder.Services.AddHostedService(services => services.GetRequiredService<GameHost>());

var app = builder.Build();
app.UseWebSockets();
app.UseDefaultFiles();
app.UseStaticFiles();

app.Map("/ws", async (HttpContext context, GameHost game, IHostApplicationLifetime lifetime) =>
{
    // Browsers let any website open a WebSocket to localhost, so only accept our own page.
    var sameSite = Uri.TryCreate(context.Request.Headers.Origin, UriKind.Absolute, out var origin)
        && origin.Authority == context.Request.Host.Value;
    if (!context.WebSockets.IsWebSocketRequest || !sameSite)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    await PlayerConnection.RunAsync(socket, game, lifetime.ApplicationStopping);
});

app.Lifetime.ApplicationStarted.Register(() =>
    app.Logger.LogInformation("Asteroids is running. Open {Url} in two browser windows. Press Ctrl+C to stop.", string.Join(", ", app.Urls)));

app.Run();
