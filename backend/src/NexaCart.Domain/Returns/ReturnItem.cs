namespace NexaCart.Domain.Returns;

/// <summary>Some pieces of one item of the order.</summary>
public sealed class ReturnItem
{
    public Guid Id { get; private set; }
    public Guid ReturnRequestId { get; private set; }
    public required Guid OrderItemId { get; init; }
    public required int Quantity { get; init; }

    /// <summary>How many of them can be sold again. Null until the store has them.</summary>
    public int? RestockedQuantity { get; internal set; }
}
