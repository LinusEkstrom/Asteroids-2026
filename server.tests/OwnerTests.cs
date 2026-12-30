using System.Net;
using System.Net.Http.Json;
using System.Text;
using Asteroids.Server.Game;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Asteroids.Server.Tests;

public class OwnerTests
{
    private const string Password = "correct horse åäö";
    private static readonly Visitor Away = new("1.2.3.4", false);
    private static readonly Visitor AtHome = new("192.168.1.20", true);

    private static HighScore Run(string name, int score = 100, int ship = 1) =>
        new(name, 0, score, 0, WorldSize.Small, null, new DateTime(2026, 12, 30, 1, 2, 3, DateTimeKind.Utc).AddTicks(4567), "abcd1234", 1, ship);

    [Fact]
    public void Only_this_computer_needs_no_password()
    {
        var owner = new Owner(Password, new VisitorLimits());
        Assert.Null(owner.Refuses(Visitor.Here, null));
        foreach (var visitor in new[] { Away, AtHome })
        {
            Assert.Equal(401, owner.Refuses(visitor, null));
            Assert.Equal(401, owner.Refuses(visitor, "wrong"));
            Assert.Null(owner.Refuses(visitor, Password));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("            ")]
    [InlineData("too short")]
    public void Without_a_good_password_nobody_elsewhere_is_the_owner(string? password)
    {
        var owner = new Owner(password, new VisitorLimits());
        Assert.Equal(403, owner.Refuses(Away, password));
        Assert.Equal(403, owner.Refuses(AtHome, password));
        Assert.Null(owner.Refuses(Visitor.Here, null));
    }

    [Fact]
    public void After_too_many_wrong_passwords_even_the_right_one_has_to_wait()
    {
        var owner = new Owner(Password, new VisitorLimits());
        for (var i = 0; i < VisitorLimits.WrongPasswords; i++) Assert.Equal(401, owner.Refuses(Away, "wrong"));
        Assert.Equal(429, owner.Refuses(Away, Password));
        Assert.Null(owner.Refuses(AtHome, Password));
    }

    [Fact]
    public async Task One_score_is_deleted_and_the_others_stay()
    {
        var scores = new HighScores(null);
        // The same but for the name, as when somebody takes over a ship.
        foreach (var name in new[] { "Ann", "Rude", "Bo" }) scores.Add(Run(name));
        var visitor = Away;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(scores);
        builder.Services.AddSingleton(new Owner(Password, new VisitorLimits()));
        await using var app = builder.Build();
        app.MapDeleteScore(_ => visitor);
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri(app.Urls.Single()) };
        async Task<HttpStatusCode> Delete(string name, string? password)
        {
            using var answer = await client.PostAsJsonAsync("/highscores/delete", new DeleteScore(Run(name), password), Json.Options);
            return answer.StatusCode;
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await Delete("Rude", null));
        Assert.Equal(HttpStatusCode.Unauthorized, await Delete("Rude", "wrong"));
        Assert.Equal(3, scores.List().Count);
        Assert.Equal(HttpStatusCode.NoContent, await Delete("Rude", Password));
        Assert.Equal(["Ann", "Bo"], scores.List().Select(s => s.Name));
        Assert.Equal(HttpStatusCode.NotFound, await Delete("Rude", Password));

        // Another website can only send plain text or a form without asking first.
        visitor = Visitor.Here;
        using var text = new StringContent("{}", Encoding.UTF8, "text/plain");
        using var refused = await client.PostAsync("/highscores/delete", text);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, refused.StatusCode);
    }

    [Fact]
    public void A_deleted_score_is_gone_after_a_restart()
    {
        var folder = Directory.CreateTempSubdirectory("asteroids-test").FullName;
        try
        {
            var file = Path.Combine(folder, "scores.json");
            var scores = new HighScores(file);
            scores.Add(Run("Ann"));
            scores.Add(Run("Rude", 200));
            Assert.True(new HighScores(file).Remove(Run("Rude", 200)));
            Assert.Equal(["Ann"], new HighScores(file).List().Select(s => s.Name));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
