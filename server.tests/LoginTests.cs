using System.Net;
using System.Net.Http.Json;
using System.Web;
using Asteroids.Server.Game;
using Microsoft.AspNetCore.Authentication.Facebook;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Asteroids.Server.Tests;

/// <summary>Logs in at stand-ins for Google and Facebook, which run on this computer.</summary>
public sealed class LoginTests : IAsyncLifetime
{
    private static readonly LoginKeys Keys = new("our-id", "our-secret");
    private static readonly Logins Both = new(Keys, Keys, []);
    private readonly string _folder = Directory.CreateTempSubdirectory("asteroids-test").FullName;
    private readonly List<WebApplication> _apps = [];
    private string _provider = "";
    /// <summary>Who sits at the browser, according to Google and Facebook.</summary>
    private string _user = "111";
    private string? _tokenRequest;

    public async Task InitializeAsync()
    {
        var app = Build(_ => { });
        app.MapPost("/token", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            _tokenRequest = string.Join("&", form.Select(f => $"{f.Key}={f.Value}"));
            return form["code"] == "good" && form["client_secret"] == Keys.Secret ? Results.Json(new { access_token = "token", token_type = "Bearer" }) : Results.BadRequest(new { error = "invalid_grant" });
        });
        app.MapGet("/google", () => new { sub = _user, name = "Real Name", email = "real@example.com" });
        app.MapGet("/facebook", () => new { id = _user, name = "Real Name" });
        await app.StartAsync();
        _provider = app.Urls.Single();
    }

    public async Task DisposeAsync()
    {
        foreach (var app in _apps) await app.DisposeAsync();
        Directory.Delete(_folder, recursive: true);
    }

    private WebApplication Build(Action<WebApplicationBuilder> add)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        add(builder);
        var app = builder.Build();
        _apps.Add(app);
        return app;
    }

    /// <summary>The address of a new game server, which uses the same folder each time.</summary>
    private async Task<string> StartAsync(Logins? logins = null, bool behindProxy = false)
    {
        logins ??= Both;
        var app = Build(builder =>
        {
            builder.Services.AddSingleton(new VisitorLimits());
            builder.Services.AddSingleton(new HighScores(ScoresFile));
            builder.Services.AddLogins(logins, _folder, behindProxy);
            if (logins.Google is not null) builder.Services.PostConfigure<GoogleOptions>(GoogleDefaults.AuthenticationScheme, o => (o.TokenEndpoint, o.UserInformationEndpoint) = (_provider + "/token", _provider + "/google"));
            if (logins.Facebook is not null) builder.Services.PostConfigure<FacebookOptions>(FacebookDefaults.AuthenticationScheme, o => (o.TokenEndpoint, o.UserInformationEndpoint) = (_provider + "/token", _provider + "/facebook"));
        });
        app.UseLogins(logins);
        app.MapAccounts(logins, _ => Visitor.Here);
        await app.StartAsync();
        return app.Urls.Single().Replace("127.0.0.1", "localhost");
    }

    private string ScoresFile => Path.Combine(_folder, "highscores.json");

    private static HttpClient Browser(string address, CookieContainer? cookies = null)
    {
        var client = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false, CookieContainer = cookies ?? new() }) { BaseAddress = new Uri(address) };
        client.DefaultRequestHeaders.Add("Origin", address);
        return client;
    }

    /// <summary>Goes to the login, and comes back with an answer. Returns where that leads.</summary>
    private static async Task<string> LogInAsync(HttpClient browser, string name = "google", string answer = "code=good", string query = "")
    {
        using var away = await browser.GetAsync($"/login/{name}{query}");
        Assert.Equal(HttpStatusCode.Redirect, away.StatusCode);
        var state = HttpUtility.ParseQueryString(away.Headers.Location!.Query)["state"];
        using var back = await browser.GetAsync($"/login/{name}/done?{answer}&state={Uri.EscapeDataString(state!)}");
        Assert.Equal(HttpStatusCode.Redirect, back.StatusCode);
        return back.Headers.Location!.OriginalString;
    }

    private static async Task<AccountAnswer> AccountAsync(HttpClient browser) => (await browser.GetFromJsonAsync<AccountAnswer>("/account", Json.Options))!;

    private static async Task<HttpStatusCode> PostAsync(HttpClient browser, string path, object? body = null)
    {
        using var answer = await browser.PostAsJsonAsync(path, body ?? new { }, Json.Options);
        return answer.StatusCode;
    }

    [Theory]
    [InlineData("google", "https://accounts.google.com/", "openid profile")]
    [InlineData("facebook", "https://www.facebook.com/", "public_profile")]
    public async Task Logging_in_asks_only_who_it_is_and_remembers_the_settings(string name, string page, string scope)
    {
        var address = await StartAsync();
        using var browser = Browser(address);
        using (var away = await browser.GetAsync($"/login/{name}"))
        {
            Assert.StartsWith(page, away.Headers.Location!.OriginalString);
            var asked = HttpUtility.ParseQueryString(away.Headers.Location.Query);
            Assert.Equal(("our-id", scope, $"{address}/login/{name}/done"), (asked["client_id"], asked["scope"], asked["redirect_uri"]));
        }
        Assert.Null((await AccountAsync(browser)).Provider);

        Assert.Equal("/?login=done&game=BCDFGHJ", await LogInAsync(browser, name, query: "?game=BCDFGHJ"));
        Assert.Contains("code_verifier=", _tokenRequest);
        Assert.Equal(name, (await AccountAsync(browser)).Provider);
        Assert.Equal(HttpStatusCode.NoContent, await PostAsync(browser, "/account/settings", new { name = "Ann", color = 3 }));
        Assert.Equal(HttpStatusCode.NoContent, await PostAsync(browser, "/account/settings", new { hero = 2, sound = new { music = 0.5, effects = 1, track = 1 } }));

        // Another browser, and the server has been restarted.
        using var other = Browser(await StartAsync());
        await LogInAsync(other, name);
        Assert.Equal(new PlayerSettings("Ann", 3, 2, null, new(0.5, 1, 1)), (await AccountAsync(other)).Settings);
        var saved = await File.ReadAllTextAsync(Path.Combine(_folder, "accounts.json"));
        Assert.DoesNotContain("real", saved, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_restart_keeps_people_logged_in_and_the_cookie_is_hidden_from_the_page()
    {
        var cookies = new CookieContainer();
        var first = await StartAsync();
        using (var browser = Browser(first, cookies)) await LogInAsync(browser);
        var cookie = cookies.GetAllCookies().Single(c => c.Name == "asteroids.login");
        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Expires > DateTime.Now.AddDays(100));
        // Cookies don't care about ports.
        using var again = Browser(await StartAsync(), cookies);
        Assert.Equal("google", (await AccountAsync(again)).Provider);
    }

    [Fact]
    public async Task Everyone_has_their_own_account_even_with_the_same_number_at_Google_and_Facebook()
    {
        var address = await StartAsync();
        using var ann = Browser(address);
        await LogInAsync(ann);
        await PostAsync(ann, "/account/settings", new { name = "Ann" });
        using var bo = Browser(address);
        await LogInAsync(bo, "facebook");
        Assert.Equal(new PlayerSettings(), (await AccountAsync(bo)).Settings);
        _user = "222";
        using var cia = Browser(address);
        await LogInAsync(cia);
        Assert.Equal(new PlayerSettings(), (await AccountAsync(cia)).Settings);
    }

    [Fact]
    public async Task A_login_that_is_cancelled_or_goes_wrong_leads_back_to_the_page()
    {
        using var browser = Browser(await StartAsync());
        Assert.Equal("/?login=cancelled&game=BCDFGHJ", await LogInAsync(browser, answer: "error=access_denied", query: "?game=BCDFGHJ"));
        Assert.Equal("/?login=failed", await LogInAsync(browser, answer: "code=bad"));
        using var made = await browser.GetAsync("/login/google/done?code=good&state=made-up");
        Assert.Equal("/?login=failed", made.Headers.Location!.OriginalString);
        // Someone else's answer doesn't log you in.
        using var victim = Browser(browser.BaseAddress!.OriginalString);
        using var away = await browser.GetAsync("/login/google");
        var state = HttpUtility.ParseQueryString(away.Headers.Location!.Query)["state"];
        using var tricked = await victim.GetAsync($"/login/google/done?code=good&state={Uri.EscapeDataString(state!)}");
        Assert.Equal("/?login=failed", tricked.Headers.Location!.OriginalString);
        Assert.Null((await AccountAsync(victim)).Provider);
        Assert.Null((await AccountAsync(browser)).Provider);
    }

    [Fact]
    public async Task Only_a_game_can_be_come_back_to()
    {
        using var browser = Browser(await StartAsync());
        Assert.Equal("/?login=done", await LogInAsync(browser, query: "?game=" + Uri.EscapeDataString("//evil.example")));
        using var unknown = await browser.GetAsync("/login/myspace");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Other_websites_and_strangers_change_nothing()
    {
        var address = await StartAsync();
        var cookies = new CookieContainer();
        using var browser = Browser(address, cookies);
        Assert.Equal(HttpStatusCode.Unauthorized, await PostAsync(browser, "/account/settings", new { name = "Ann" }));
        await LogInAsync(browser);
        using var website = Browser(address, cookies);
        website.DefaultRequestHeaders.Remove("Origin");
        website.DefaultRequestHeaders.Add("Origin", "https://evil.example");
        foreach (var path in new[] { "settings", "logout", "delete" }) Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(website, $"/account/{path}", new { name = "Evil" }));
        Assert.Equal(new PlayerSettings(), (await AccountAsync(browser)).Settings);
    }

    [Fact]
    public async Task Logging_out_keeps_the_account_and_deleting_it_logs_out_everywhere()
    {
        var address = await StartAsync();
        using var browser = Browser(address);
        await LogInAsync(browser);
        await PostAsync(browser, "/account/settings", new { name = "Ann" });
        Assert.Equal(HttpStatusCode.OK, await PostAsync(browser, "/account/logout"));
        Assert.Null((await AccountAsync(browser)).Provider);

        await LogInAsync(browser);
        using var phone = Browser(address);
        await LogInAsync(phone);
        Assert.Equal("Ann", (await AccountAsync(phone)).Settings!.Name);
        Assert.Equal(HttpStatusCode.OK, await PostAsync(browser, "/account/delete"));
        Assert.Null((await AccountAsync(phone)).Provider);
        await LogInAsync(browser);
        Assert.Equal(new PlayerSettings(), (await AccountAsync(browser)).Settings);
        Assert.Null((await AccountAsync(phone)).Provider);
    }

    [Fact]
    public async Task Statistics_and_the_mark_beside_a_score_go_with_the_account()
    {
        var first = await StartAsync();
        using var browser = Browser(first);
        Assert.Null((await AccountAsync(browser)).Statistics);
        await LogInAsync(browser);
        Assert.Equal(0, (await AccountAsync(browser)).Statistics!.Matches);
        var id = _apps[^1].Services.GetRequiredService<Accounts>().LogIn("google", _user).Id;
        _apps[^1].Services.GetRequiredService<Accounts>().Count(id, new(MatchOutcome.Won, 500, 2, 1, 80, 60, Difficulty.Hard, (Hero)1));
        _apps[^1].Services.GetRequiredService<HighScores>().Add(new("Ann", 0, 500, 2, WorldSize.Small, Difficulty.Hard, DateTime.UtcNow, "BCDF", 1, 1, "google", id));

        using var other = Browser(await StartAsync()); // After a restart.
        await LogInAsync(other);
        Assert.Equal((1, 1, 500L), (await AccountAsync(other)).Statistics is { } s ? (s.Matches, s.Won, s.Score) : default);
        Assert.Equal(HttpStatusCode.OK, await PostAsync(other, "/account/delete"));
        Assert.DoesNotContain(id, await File.ReadAllTextAsync(ScoresFile));
        Assert.Null(Assert.Single(_apps[^1].Services.GetRequiredService<HighScores>().List()).Provider);
        await LogInAsync(other);
        Assert.Equal(0, (await AccountAsync(other)).Statistics!.Matches);
    }

    [Fact]
    public async Task Without_settings_there_is_nothing_to_log_in_with()
    {
        using var browser = Browser(await StartAsync(new(null, null, [])));
        var account = await AccountAsync(browser);
        Assert.Empty(account.Logins);
        Assert.Null(account.Provider);
        using var login = await browser.GetAsync("/login/google");
        Assert.Equal(HttpStatusCode.NotFound, login.StatusCode);
        Assert.Empty(Directory.GetFileSystemEntries(_folder));
    }

    [Fact]
    public async Task Behind_a_proxy_the_way_back_is_https_and_so_is_the_cookie()
    {
        using var browser = Browser(await StartAsync(new(Keys, null, []), behindProxy: true));
        browser.DefaultRequestHeaders.Host = "game.example";
        Assert.Empty((await AccountAsync(browser)).Logins); // Not over http.
        browser.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        Assert.Equal(["google"], (await AccountAsync(browser)).Logins);
        using var away = await browser.GetAsync("/login/google");
        Assert.Equal("https://game.example/login/google/done", HttpUtility.ParseQueryString(away.Headers.Location!.Query)["redirect_uri"]);
        Assert.Contains("secure", away.Headers.GetValues("Set-Cookie").Single());
    }

    [Fact]
    public void A_login_needs_both_of_its_settings()
    {
        static Logins Read(params (string, string)[] settings) =>
            Logins.From(new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(s => s.Item1, s => (string?)s.Item2)).Build());
        Assert.False(Read().Any);
        var half = Read(("GoogleId", "a"), ("GoogleSecret", " b "), ("FacebookId", "c"));
        Assert.Equal((new LoginKeys("a", "b"), null), (half.Google, half.Facebook));
        Assert.Equal(["Facebook"], half.HalfSet);
        Assert.Equal(["google"], half.Names);
    }

    [Fact]
    public void Nonsense_and_rude_names_are_left_out()
    {
        var good = new PlayerSettings("Ann", 7, 4, new(2, 4, 3, 1), new(0, 1, 0), 2);
        Assert.Equal(good, good.Checked());
        Assert.Equal(new PlayerSettings(), new PlayerSettings("fuck", World.MaxShips, HeroClass.Count, new(3, 1, 0, 0), new(double.NaN, 1, 0), 3).Checked());
        Assert.Equal(new PlayerSettings("A b"), new PlayerSettings(" A \n b ", -1, -1, new(0, 0, 0, 0), new(0, 2, 0)).Checked());
        Assert.Equal(good with { Color = 1 }, good.With(new(Color: 1)));
    }
}
