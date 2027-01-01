namespace NexaCart.Infrastructure.Auditing;

public sealed class AuditLogEntry
{
    public long Id { get; init; }

    public Guid? UserId { get; init; }

    public required string Action { get; init; }

    public required string EntityName { get; init; }

    public required string EntityId { get; init; }

    /// <summary>JSON.</summary>
    public string? Details { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}
