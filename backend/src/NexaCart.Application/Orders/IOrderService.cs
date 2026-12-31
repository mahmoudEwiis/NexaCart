using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Orders;

/// <summary>The orders of one customer. Every method only sees that customer's orders.</summary>
public interface IOrderService
{
    /// <summary>Returns what ordering the cart to this address would cost. Changes and reserves nothing.</summary>
    Task<OrderPreviewResponse> PreviewAsync(int userId, int addressId, CancellationToken cancellationToken);

    /// <summary>
    /// Orders everything in the cart, reserves the stock and empties the cart: all of it or nothing. The same key
    /// always returns the same order, even at the same moment.
    /// </summary>
    Task<PlacedOrder> PlaceAsync(
        int userId, Guid idempotencyKey, PlaceOrderRequest request, CancellationToken cancellationToken);

    Task<PagedResult<OrderSummary>> GetAllAsync(int userId, MyOrdersQuery query, CancellationToken cancellationToken);

    Task<OrderResponse> GetAsync(int userId, int id, CancellationToken cancellationToken);
}
