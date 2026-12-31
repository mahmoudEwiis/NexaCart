using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace NexaCart.API.RateLimiting;

/// <summary>
/// Slows down guessing across many accounts, and guessing coupon codes. The lockout in Identity protects a single account.
/// </summary>
public static class RateLimitingExtensions
{
    public const string CredentialsPolicy = "credentials";
    public const string SessionPolicy = "session";
    public const string CouponsPolicy = "coupons";

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitOptions>()
            .BindConfiguration(RateLimitOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services.AddRateLimiter(limiter =>
        {
            // The status code pages middleware adds the standard error body.
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };
            limiter.AddPolicy(CredentialsPolicy, context => PerAddress(context, options => options.CredentialsPerMinute));
            limiter.AddPolicy(SessionPolicy, context => PerAddress(context, options => options.SessionPerMinute));
            limiter.AddPolicy(CouponsPolicy, context => PerAddress(context, options => options.CouponsPerMinute));
        });
    }

    private static RateLimitPartition<string> PerAddress(HttpContext context, Func<RateLimitOptions, int> getLimit)
    {
        var options = context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

        return RateLimitPartition.GetFixedWindowLimiter(
            GetClientKey(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = getLimit(options),
                Window = TimeSpan.FromMinutes(1)
            });
    }

    /// <summary>The part of an address that identifies one client.</summary>
    private static string GetClientKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        // One IPv6 customer usually has a whole /64, so single addresses would be trivial to change.
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }
}
