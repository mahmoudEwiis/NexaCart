using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Inventory;

/// <summary>Shows employees the stock and lets them correct it.</summary>
public interface IInventoryService
{
    /// <summary>Returns the stock of the variants that match the filters, those of the newest products first.</summary>
    Task<PagedResult<InventoryItemResponse>> GetAllAsync(InventoryQuery query, CancellationToken cancellationToken);

    /// <summary>Returns what is for sale and is running out or has run out, the emptiest first.</summary>
    Task<PagedResult<InventoryItemResponse>> GetLowStockAsync(
        LowStockQuery query, CancellationToken cancellationToken);

    /// <summary>Returns the changes that match the filters, the newest first.</summary>
    Task<PagedResult<InventoryTransactionResponse>> GetTransactionsAsync(
        InventoryTransactionQuery query, CancellationToken cancellationToken);

    /// <summary>Returns the last days of a product. Days without a change are left out.</summary>
    Task<StockActivityResponse> GetActivityAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Adds or removes stock. Reserved stock can't be removed.</summary>
    Task<InventoryItemResponse> AdjustAsync(StockAdjustmentRequest request, CancellationToken cancellationToken);

    Task<InventoryItemResponse> SetLowStockThresholdAsync(
        Guid variantId, LowStockThresholdRequest request, CancellationToken cancellationToken);
}
