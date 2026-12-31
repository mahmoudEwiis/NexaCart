namespace NexaCart.Domain.Inventory;

/// <summary>Why a stock changed. The names are stored, so never rename one.</summary>
public enum InventoryTransactionType
{
    /// <summary>New stock arrived.</summary>
    StockReceived,

    /// <summary>An employee found more than was recorded.</summary>
    StockAdjustmentIncrease,

    /// <summary>An employee removed stock, such as a damaged piece.</summary>
    StockAdjustmentDecrease,

    /// <summary>Kept for an order that was just placed.</summary>
    OrderReservation,

    /// <summary>The order was cancelled, so others can buy it again.</summary>
    ReservationRelease,

    /// <summary>Left the store with a shipped order.</summary>
    OrderDeduction,

    /// <summary>A shipped order came back.</summary>
    ReturnRestock
}
