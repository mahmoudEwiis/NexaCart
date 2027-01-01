namespace NexaCart.Infrastructure.Identity;

/// <summary>A signed-in device. It accepts one refresh token at a time, which changes on every use.</summary>
public sealed class UserSession
{
    public const int UserAgentMaxLength = 256;

    public Guid Id { get; init; }

    public Guid UserId { get; init; }

    /// <summary>SHA-256 of the current token. The token itself is only ever sent to the client.</summary>
    public required string TokenHash { get; init; }

    public string? PreviousTokenHash { get; init; }

    public string? UserAgent { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset LastUsedAt { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }

    public DateTimeOffset? RevokedAt { get; init; }
}
