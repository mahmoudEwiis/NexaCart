namespace NexaCart.Domain.Inventory;

/// <summary>One change of a stock. Transactions are never changed or deleted.</summary>
public sealed class InventoryTransaction
{
    public long Id { get; private set; }
    public required Guid ProductVariantId { get; init; }
    public required InventoryTransactionType Type { get; init; }

    /// <summary>Always positive: the type says what happened to it.</summary>
    public required int Quantity { get; init; }

    /// <summary>What was on hand after the change.</summary>
    public required int OnHandAfter { get; init; }

    /// <summary>What was reserved after the change.</summary>
    public required int ReservedAfter { get; init; }

    public InventoryReferenceType? ReferenceType { get; init; }
    public Guid? ReferenceId { get; init; }

    /// <summary>What the employee wrote.</summary>
    public string? Reason { get; init; }

    /// <summary>Null when the system did it.</summary>
    public Guid? CreatedByUserId { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
