using NexaCart.Application.Auth;

namespace NexaCart.API.Common;

/// <summary>Keeps the refresh token out of reach of scripts and of every endpoint that doesn't need it.</summary>
public static class RefreshTokenCookie
{
    public const string Name = "refresh_token";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Write(HttpResponse response, AuthTokens tokens) =>
        response.Cookies.Append(Name, tokens.RefreshToken, CreateOptions(tokens.RefreshTokenExpiresAt));

    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, CreateOptions(expires: null));

    private static CookieOptions CreateOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        // Browsers also accept this on http://localhost.
        Secure = true,
        // Other sites can't make the browser send it, so they can't refresh or end a session.
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/auth",
        Expires = expires,
        IsEssential = true
    };
}
