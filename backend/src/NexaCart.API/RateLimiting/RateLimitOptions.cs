using System.ComponentModel.DataAnnotations;

namespace NexaCart.API.RateLimiting;

/// <summary>How many requests one client address can send per minute.</summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>For endpoints that check or create credentials.</summary>
    [Range(1, 100_000)]
    public int CredentialsPerMinute { get; init; } = 10;

    /// <summary>For refreshing and ending sessions, which every open tab does.</summary>
    [Range(1, 100_000)]
    public int SessionPerMinute { get; init; } = 60;

    /// <summary>For typing coupon codes, so nobody can try them all.</summary>
    [Range(1, 100_000)]
    public int CouponsPerMinute { get; init; } = 10;
}
