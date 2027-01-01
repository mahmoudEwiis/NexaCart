namespace NexaCart.Domain.Orders;

/// <summary>One step in the history of an order. Steps are never changed or deleted.</summary>
public sealed class OrderStatusChange
{
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }

    /// <summary>Null for the first step, when the order was placed.</summary>
    public OrderStatus? OldStatus { get; init; }

    public required OrderStatus NewStatus { get; init; }

    /// <summary>Null when the system did it.</summary>
    public Guid? ChangedByUserId { get; init; }

    /// <summary>Such as the reason for cancelling it.</summary>
    public string? Note { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
