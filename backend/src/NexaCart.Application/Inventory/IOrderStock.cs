namespace NexaCart.Application.Inventory;

/// <summary>
/// Moves the stock of an order. Call it in the transaction that changes the order, so both are saved or neither.
/// Repeating a call changes nothing, even at the same moment.
/// </summary>
public interface IOrderStock
{
    /// <summary>
    /// Keeps the items for the order: all of them, or none when one doesn't have enough. An order whose reservation
    /// was released can reserve again.
    /// </summary>
    Task ReserveAsync(Guid orderId, IReadOnlyCollection<OrderStockItem> items, CancellationToken cancellationToken);

    /// <summary>Lets others buy what is still reserved for the order, if anything is.</summary>
    Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Takes what is reserved for the order out of the store.</summary>
    Task DeductAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>Puts back everything that left the store with the order.</summary>
    Task RestockAsync(Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Puts back some of what left the store with the order, but never more than that. Repeating this call adds them
    /// again, unlike the others.
    /// </summary>
    Task RestockItemsAsync(
        Guid orderId, IReadOnlyCollection<OrderStockItem> items, CancellationToken cancellationToken);
}

public sealed record OrderStockItem(Guid ProductVariantId, int Quantity);
