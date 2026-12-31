using NexaCart.Application.Carts;

namespace NexaCart.API.Common;

/// <summary>Remembers the cart of a guest, out of reach of scripts and of every endpoint that doesn't need it.</summary>
public static class GuestCartCookie
{
    public const string Name = "guest_cart";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Write(HttpResponse response, GuestToken token) =>
        response.Cookies.Append(Name, token.Value, CreateOptions(token.ExpiresAt));

    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, CreateOptions(expires: null));

    private static CookieOptions CreateOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        // Browsers also accept this on http://localhost.
        Secure = true,
        // Other sites can't make the browser send it, so they can't change the cart.
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/cart",
        Expires = expires,
        IsEssential = true
    };
}
