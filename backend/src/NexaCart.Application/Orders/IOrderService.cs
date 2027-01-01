using NexaCart.Application.Carts;
using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Orders;

/// <summary>The orders of one customer. Every method only sees that customer's orders.</summary>
public interface IOrderService
{
    /// <summary>Returns what ordering the cart to this address would cost. Changes and reserves nothing.</summary>
    Task<OrderPreviewResponse> PreviewAsync(Guid userId, Guid addressId, CancellationToken cancellationToken);

    /// <summary>
    /// Orders everything in the cart, reserves the stock and empties the cart: all of it or nothing. The same key
    /// always returns the same order, even at the same moment.
    /// </summary>
    Task<PlacedOrder> PlaceAsync(
        Guid userId, Guid idempotencyKey, PlaceOrderRequest request, CancellationToken cancellationToken);

    Task<PagedResult<OrderSummary>> GetAllAsync(Guid userId, MyOrdersQuery query, CancellationToken cancellationToken);

    /// <summary>Stops an order that isn't being prepared yet, and lets others buy what it reserved.</summary>
    Task<OrderResponse> CancelAsync(
        Guid userId, Guid id, CancelOrderRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Adds everything in an order to the customer's cart, as far as it can still be bought, with today's prices.
    /// Says what didn't fit.
    /// </summary>
    Task<CartMergeResponse> ReorderAsync(Guid userId, Guid id, CancellationToken cancellationToken);

    Task<OrderResponse> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken);
}
