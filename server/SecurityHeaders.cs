namespace Asteroids.Server;

/// <summary>Tells browsers what the page may do, so that a mistake in it, or another website, can do less harm.</summary>
public static class SecurityHeaders
{
    /// <summary>Everything comes from this server, except the icon, which is written in the page. Scripts and styles inside the page are blocked, so keep them in files.</summary>
    public const string ContentPolicy = "default-src 'self'; img-src 'self' data:; object-src 'none'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    /// <summary>Adds the headers to every answer. Has to come before what answers.</summary>
    public static void UseSecurityHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = ContentPolicy;
        headers.XFrameOptions = "DENY"; // The same as frame-ancestors, for old browsers.
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "same-origin"; // The address can hold the code of a game.
        return next(context);
    });
}
