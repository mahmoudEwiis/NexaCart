namespace NexaCart.Domain.Inventory;

/// <summary>
/// The stock of one variant. The quantities only change together with an <see cref="InventoryTransaction"/>, so they
/// can't be set here.
/// </summary>
public sealed class InventoryItem
{
    public const int DefaultLowStockThreshold = 5;

    public Guid ProductVariantId { get; private set; }

    /// <summary>What is in the store, including what is reserved.</summary>
    public int OnHandQuantity { get; private set; }

    /// <summary>What is kept for orders that haven't been shipped. Never more than what is on hand.</summary>
    public int ReservedQuantity { get; private set; }

    /// <summary>Employees are warned when no more than this can be sold.</summary>
    public int LowStockThreshold { get; private set; } = DefaultLowStockThreshold;

    /// <summary>When a quantity last changed.</summary>
    public DateTimeOffset? UpdatedAt { get; private set; }
}
