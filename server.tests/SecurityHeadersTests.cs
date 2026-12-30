using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Asteroids.Server.Tests;

public class SecurityHeadersTests
{
    [Theory]
    [InlineData("/there")]
    [InlineData("/missing")]
    public async Task Every_answer_says_what_the_page_may_do_and_that_no_site_may_frame_it(string path)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        app.UseSecurityHeaders();
        app.MapGet("/there", () => "Hello");
        await app.StartAsync();

        using var client = new HttpClient(new HttpClientHandler { UseProxy = false });
        using var answer = await client.GetAsync(app.Urls.Single() + path);
        string Header(string name) => answer.Headers.GetValues(name).Single();
        Assert.Contains("default-src 'self'", Header("Content-Security-Policy"));
        Assert.Contains("frame-ancestors 'none'", Header("Content-Security-Policy"));
        Assert.DoesNotContain("unsafe", Header("Content-Security-Policy"));
        Assert.Equal(("DENY", "nosniff", "same-origin"), (Header("X-Frame-Options"), Header("X-Content-Type-Options"), Header("Referrer-Policy")));
    }
}
