using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Facebook;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;

namespace Asteroids.Server;

/// <summary>What Google or Facebook gave this game, to recognize it when it asks who somebody is. The secret must stay on the server.</summary>
public sealed record LoginKeys(string Id, string Secret);

/// <summary>Which logins this server offers. Without any, everyone plays without an account and nothing about logins runs.</summary>
/// <param name="HalfSet">Those with only one of the two settings.</param>
public sealed record Logins(LoginKeys? Google, LoginKeys? Facebook, IReadOnlyList<string> HalfSet)
{
    public bool Any => Google is not null || Facebook is not null;
    public IReadOnlyList<string> Names => [.. Google is null ? [] : new[] { "google" }, .. Facebook is null ? [] : new[] { "facebook" }];

    /// <summary>Reads GoogleId, GoogleSecret, FacebookId and FacebookSecret.</summary>
    public static Logins From(IConfiguration settings)
    {
        var half = new List<string>();
        LoginKeys? Keys(string name)
        {
            var (id, secret) = (settings[name + "Id"]?.Trim(), settings[name + "Secret"]?.Trim());
            if (string.IsNullOrEmpty(id) && string.IsNullOrEmpty(secret)) return null;
            if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(secret)) return new(id, secret);
            half.Add(name);
            return null;
        }
        return new(Keys("Google"), Keys("Facebook"), half);
    }
}

/// <summary>What the page needs to know. Provider, Settings and Statistics are null for somebody who hasn't logged in.</summary>
public sealed record AccountAnswer(IReadOnlyList<string> Logins, string? Provider, PlayerSettings? Settings, PlayerStatistics? Statistics);

/// <summary>ASP.NET Core does the logging in, and a cookie that the page can't read remembers it.</summary>
public static class LoginRequests
{
    public static readonly TimeSpan StaysLoggedIn = TimeSpan.FromDays(180);
    private const string AccountId = "account";
    private const string Done = "/?login=done";

    /// <param name="folder">Where the accounts are kept, and the keys that cookies are locked with.</param>
    /// <param name="behindProxy">Whether every connection comes through a hosting service.</param>
    public static void AddLogins(this IServiceCollection services, Logins logins, string folder, bool behindProxy)
    {
        if (!logins.Any) return;
        services.AddSingleton(s => new Accounts(Path.Combine(folder, "accounts.json"), s.GetService<ILogger<Accounts>>()));
        // Kept on the disk, or everyone would be logged out whenever the server restarts.
        services.AddDataProtection().SetApplicationName("Asteroids").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(folder, "keys")));
        if (behindProxy)
            services.Configure<ForwardedHeadersOptions>(o =>
            {
                // The service takes care of https and says so here. Without it, Google would be told an http address.
                o.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
                o.KnownIPNetworks.Clear();
                o.KnownProxies.Clear();
            });

        var login = services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
        {
            o.Cookie.Name = "asteroids.login";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.ExpireTimeSpan = StaysLoggedIn;
            o.SlidingExpiration = true;
            o.Events.OnValidatePrincipal = async context =>
            {
                if (AccountOf(context.HttpContext, context.Principal) is not null) return;
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
            };
        });
        if (logins.Google is { } google)
            login.AddGoogle(o =>
            {
                Prepare(o, "google", google);
                // Google wants at least one of "profile" and "email" with it.
                o.Scope.Add("openid");
                o.Scope.Add("profile");
                o.ClaimActions.MapJsonKey(ClaimTypes.NameIdentifier, "sub");
            });
        if (logins.Facebook is { } facebook)
            login.AddFacebook(o =>
            {
                Prepare(o, "facebook", facebook);
                o.Scope.Add("public_profile");
                o.Fields.Clear();
                o.Fields.Add("id");
                o.ClaimActions.MapJsonKey(ClaimTypes.NameIdentifier, "id");
            });
    }

    private static void Prepare(OAuthOptions options, string name, LoginKeys keys)
    {
        options.ClientId = keys.Id;
        options.ClientSecret = keys.Secret;
        options.CallbackPath = $"/login/{name}/done";
        // The usual choices only work over https, and not on your own computer. These are enough for coming back from another page.
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        // No names, mail addresses or pictures: only who it is.
        options.Scope.Clear();
        options.ClaimActions.Clear();
        options.Events.OnCreatingTicket = context =>
        {
            var user = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(user)) throw new AuthenticationFailureException($"{name} didn't say who it is.");
            var account = context.HttpContext.RequestServices.GetRequiredService<Accounts>().LogIn(name, user);
            context.Principal = new(new ClaimsIdentity([new(AccountId, account.Id)], name));
            return Task.CompletedTask;
        };
        options.Events.OnAccessDenied = context => // Pressed Cancel.
        {
            context.Response.Redirect(Back(context.ReturnUrl, "cancelled"));
            context.HandleResponse();
            return Task.CompletedTask;
        };
        options.Events.OnRemoteFailure = context =>
        {
            context.HttpContext.RequestServices.GetRequiredService<ILogger<Accounts>>().LogWarning("Logging in with {Name} failed: {Problem}", name, context.Failure?.Message);
            context.Response.Redirect(Back(context.Properties?.RedirectUri, "failed"));
            context.HandleResponse();
            return Task.CompletedTask;
        };
    }

    /// <summary>The page to come back to, and how it went.</summary>
    private static string Back(string? whenDone, string result) => (whenDone ?? Done).Replace("login=done", $"login={result}");

    /// <summary>Has to come before the page and everything that needs to know the account.</summary>
    public static void UseLogins(this WebApplication app, Logins logins)
    {
        if (!logins.Any) return;
        app.UseForwardedHeaders();
        app.UseAuthentication();
    }

    public static void MapAccounts(this IEndpointRouteBuilder app, Logins logins, Func<HttpContext, Visitor> visitorOf)
    {
        // Google and Facebook only send people back to an https address, or to the computer that they sit at.
        IReadOnlyList<string> OfferedTo(HttpContext context) => context.Request.IsHttps || context.Request.Host.Host == "localhost" ? logins.Names : [];

        app.MapGet("/account", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var account = logins.Any ? AccountOf(context, context.User) : null;
            return Results.Json(new AccountAnswer(OfferedTo(context), account?.Provider, account?.Settings, account is null ? null : account.Statistics ?? new()), Json.Options);
        });
        if (!logins.Any) return;

        // "?game=" is the game to come back to.
        app.MapGet("/login/{name}", (string name, string? game, HttpContext context) =>
        {
            if (!OfferedTo(context).Contains(name)) return Results.NotFound();
            var back = game is { Length: Lobby.CodeLength } && game.All(char.IsAsciiLetter) ? $"{Done}&game={game}" : Done;
            return Results.Challenge(new() { RedirectUri = back, IsPersistent = true }, [name == "google" ? GoogleDefaults.AuthenticationScheme : FacebookDefaults.AuthenticationScheme]);
        });

        app.MapPost("/account/settings", (PlayerSettings change, HttpContext context, Accounts accounts, VisitorLimits limits) =>
            Changing(context, account =>
            {
                if (!limits.TrySave(visitorOf(context))) return Results.StatusCode(StatusCodes.Status429TooManyRequests);
                accounts.Remember(account.Id, change);
                return Results.NoContent();
            })).WithMetadata(new RequestSizeLimitAttribute(4096));

        app.MapPost("/account/logout", (HttpContext context) => Changing(context, _ => Results.SignOut()));

        app.MapPost("/account/delete", (HttpContext context, Accounts accounts, HighScores scores) => Changing(context, account =>
        {
            accounts.Delete(account.Id);
            scores.Forget(account.Id);
            return Results.SignOut();
        }));
    }

    /// <summary>Only our own page may change something, and only for somebody who is logged in.</summary>
    private static IResult Changing(HttpContext context, Func<Account, IResult> change) =>
        !Visitor.IsOnOurPage(context.Request) ? Results.StatusCode(StatusCodes.Status400BadRequest)
        : AccountOf(context, context.User) is { } account ? change(account) : Results.StatusCode(StatusCodes.Status401Unauthorized);

    /// <summary>Whose browser this is, or null for somebody who hasn't logged in.</summary>
    public static string? AccountIdOf(HttpContext context, Logins logins) => logins.Any ? AccountOf(context, context.User)?.Id : null;

    private static Account? AccountOf(HttpContext context, ClaimsPrincipal? user) =>
        context.RequestServices.GetRequiredService<Accounts>().Find(user?.FindFirstValue(AccountId));
}
