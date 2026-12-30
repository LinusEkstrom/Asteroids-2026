using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace Asteroids.Server;

/// <summary>What the page sends to delete a score: all of it, so that it can't be another one by mistake.</summary>
public sealed record DeleteScore(HighScore? Score, string? Password);

/// <summary>Tells who runs this server. On the computer that it runs on, that is anyone. From elsewhere it takes the password.</summary>
/// <param name="password">From the setting "OwnerPassword". Without one, or with a short one, nobody elsewhere is the owner.</param>
public sealed class Owner(string? password, VisitorLimits limits)
{
    public const int ShortestPassword = 12;

    private readonly byte[]? _password = password?.Trim() is { Length: >= ShortestPassword } long_ ? Hash(long_) : null;

    public bool HasPassword => _password is not null;

    /// <summary>Null when it is the owner, and otherwise the status code to refuse with.</summary>
    public int? Refuses(Visitor visitor, string? tried)
    {
        if (visitor == Visitor.Here) return null;
        if (_password is null) return StatusCodes.Status403Forbidden;
        if (string.IsNullOrWhiteSpace(tried)) return StatusCodes.Status401Unauthorized;
        if (!limits.MayTryPassword(visitor)) return StatusCodes.Status429TooManyRequests;
        // Takes as long for any wrong password, so the time doesn't tell how much of it was right.
        if (CryptographicOperations.FixedTimeEquals(Hash(tried.Trim()), _password)) return null;
        limits.WrongPassword(visitor);
        return StatusCodes.Status401Unauthorized;
    }

    private static byte[] Hash(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));
}

public static class OwnerRequests
{
    /// <summary>Only takes JSON, which browsers don't let other websites send here.</summary>
    public static void MapDeleteScore(this IEndpointRouteBuilder app, Func<HttpContext, Visitor> visitorOf) =>
        app.MapPost("/highscores/delete", (DeleteScore wanted, HttpContext context, Owner owner, HighScores scores) =>
        {
            if (owner.Refuses(visitorOf(context), wanted.Password) is { } refusal) return Results.StatusCode(refusal);
            return Results.StatusCode(wanted.Score is { } score && scores.Remove(score) ? StatusCodes.Status204NoContent : StatusCodes.Status404NotFound);
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
}
