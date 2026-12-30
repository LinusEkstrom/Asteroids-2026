using System.Net;
using Microsoft.AspNetCore.Http;

namespace Asteroids.Server.Tests;

public class VisitorTests
{
    private sealed class Clock : TimeProvider
    {
        public TimeSpan Now;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch + Now;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Now.Ticks;
    }

    private readonly Clock _clock = new();
    private static readonly Visitor Away = new("1.2.3.4", false);
    private static readonly Visitor Other = new("5.6.7.8", false);

    private static Visitor From(string address, string? header = null, string value = "")
    {
        var headers = new HeaderDictionary();
        if (header is not null) headers[header] = value;
        return Visitor.Of(IPAddress.Parse(address), headers);
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("::ffff:192.168.1.20", true)]
    [InlineData("10.0.0.5", true)]
    [InlineData("172.20.1.1", true)]
    [InlineData("172.32.1.1", false)]
    [InlineData("fe80::1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("2001:db8::1", false)]
    public void Addresses_on_the_own_network_are_at_home(string address, bool atHome) => Assert.Equal(atHome, From(address).AtHome);

    [Fact]
    public void A_hosting_service_names_the_visitor_in_the_header_that_we_trust()
    {
        static Visitor Hosted(string address, params (string Name, string Value)[] sent)
        {
            var headers = new HeaderDictionary();
            foreach (var (name, value) in sent) headers.Append(name, value);
            return Visitor.Of(IPAddress.Parse(address), headers, "Fly-Client-IP");
        }

        Assert.Equal(new Visitor("1.2.3.4", false), Hosted("172.16.0.2", ("Fly-Client-IP", "1.2.3.4"), ("X-Forwarded-For", "9.9.9.9")));
        Assert.NotEqual(Hosted("172.16.0.2", ("Fly-Client-IP", "1.2.3.4")), Hosted("172.16.0.2", ("Fly-Client-IP", "1.2.3.5")));
        // Without exactly one good address nobody is trusted, and all count as one.
        var unknown = new Visitor("unknown", false);
        Assert.Equal(unknown, Hosted("172.16.0.2"));
        Assert.Equal(unknown, Hosted("127.0.0.1", ("CF-Connecting-IP", "1.2.3.4")));
        Assert.Equal(unknown, Hosted("172.16.0.2", ("Fly-Client-IP", "127.0.0.1")));
        Assert.Equal(unknown, Hosted("172.16.0.2", ("Fly-Client-IP", "nonsense")));
        Assert.Equal(unknown, Hosted("172.16.0.2", ("Fly-Client-IP", "1.2.3.4"), ("Fly-Client-IP", "5.6.7.8")));
        // Without the setting the header means nothing.
        Assert.Equal(new Visitor("8.8.8.8", false), From("8.8.8.8", "Fly-Client-IP", "1.2.3.4"));
        Assert.Equal(new Visitor("8.8.8.8", false), Visitor.Of(IPAddress.Parse("8.8.8.8"), new HeaderDictionary { ["Fly-Client-IP"] = "1.2.3.4" }, ""));
    }

    [Fact]
    public void The_address_from_a_tunnel_counts_only_when_the_tunnel_is_on_this_computer()
    {
        Assert.Equal(new Visitor("1.2.3.4", false), From("127.0.0.1", "CF-Connecting-IP", "1.2.3.4"));
        Assert.Equal(From("::1", "CF-Connecting-IP", "2001:db8:1:2::3"), From("::1", "CF-Connecting-IP", "2001:db8:1:2:9::9"));
        // Nobody becomes trusted, or someone else, by sending the header.
        Assert.False(From("::1", "CF-Connecting-IP", "127.0.0.1").AtHome);
        Assert.Equal(new Visitor("192.168.1.20", false), From("192.168.1.20", "CF-Connecting-IP", "1.2.3.4"));
        Assert.Equal(new Visitor("8.8.8.8", false), From("8.8.8.8", "CF-Connecting-IP", "1.2.3.4"));
        // Another kind of tunnel, or nonsense: not trusted, and all count as one.
        Assert.Equal(new Visitor("tunnel", false), From("127.0.0.1", "X-Forwarded-For", "1.2.3.4"));
        Assert.Equal(new Visitor("tunnel", false), From("127.0.0.1", "CF-Connecting-IP", "nonsense"));
    }

    [Fact]
    public void Each_address_and_all_together_have_a_limit_on_connections()
    {
        var limits = new VisitorLimits(_clock);
        for (var i = 0; i < VisitorLimits.Connections; i++) Assert.True(limits.TryEnter(Away));
        Assert.False(limits.TryEnter(Away));
        Assert.True(limits.TryEnter(Other));
        limits.Leave(Away);
        Assert.True(limits.TryEnter(Away));

        for (var i = VisitorLimits.Connections + 1; i < VisitorLimits.AllConnections; i++) Assert.True(limits.TryEnter(new Visitor($"visitor {i}", false)));
        Assert.False(limits.TryEnter(new Visitor("late", false)));
        Assert.True(limits.TryEnter(Visitor.Here)); // There is always room at home.
    }

    [Fact]
    public void New_games_and_wrong_codes_are_limited_by_the_minute()
    {
        var limits = new VisitorLimits(_clock);
        for (var i = 0; i < VisitorLimits.NewGames; i++) Assert.True(limits.TryMakeGame(Away));
        for (var i = 0; i < VisitorLimits.WrongCodes; i++)
        {
            Assert.True(limits.MayTryCode(Away));
            limits.GuessedWrong(Away);
        }
        Assert.False(limits.TryMakeGame(Away));
        Assert.False(limits.MayTryCode(Away));
        Assert.True(limits.TryMakeGame(Other));
        for (var i = 0; i < 20; i++) Assert.True(limits.TryMakeGame(Visitor.Here));
        _clock.Now += TimeSpan.FromSeconds(61);
        Assert.True(limits.TryMakeGame(Away));
        Assert.True(limits.MayTryCode(Away));
    }

    [Fact]
    public void Messages_may_come_in_bursts_but_not_too_fast_for_long()
    {
        var limit = new MessageLimit(_clock);
        for (var i = 0; i < 10 * MessageLimit.PerSecond; i++)
        {
            Assert.True(limit.Allows());
            _clock.Now += TimeSpan.FromSeconds(1.0 / MessageLimit.PerSecond);
        }
        for (var i = 0; i < 2 * MessageLimit.PerSecond; i++) Assert.True(limit.Allows());
        Assert.False(limit.Allows());
    }
}
