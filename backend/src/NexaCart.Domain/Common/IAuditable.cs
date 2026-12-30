namespace NexaCart.Domain.Common;

/// <summary>Entities whose timestamps are set automatically when they are saved.</summary>
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; }
    DateTimeOffset? UpdatedAt { get; }
}
