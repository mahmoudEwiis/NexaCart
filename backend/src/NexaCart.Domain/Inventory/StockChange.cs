namespace NexaCart.Domain.Inventory;

/// <summary>What a transaction adds to the two quantities. Negative when it takes away.</summary>
public readonly record struct StockChange(int OnHand, int Reserved)
{
    public static StockChange Of(InventoryTransactionType type, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        return type switch
        {
            InventoryTransactionType.StockReceived
                or InventoryTransactionType.StockAdjustmentIncrease
                or InventoryTransactionType.ReturnRestock => new StockChange(quantity, 0),
            InventoryTransactionType.StockAdjustmentDecrease => new StockChange(-quantity, 0),
            InventoryTransactionType.OrderReservation => new StockChange(0, quantity),
            InventoryTransactionType.ReservationRelease => new StockChange(0, -quantity),
            InventoryTransactionType.OrderDeduction => new StockChange(-quantity, -quantity),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown transaction type")
        };
    }
}
