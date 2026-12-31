using NexaCart.Application.Inventory;
using NexaCart.Domain.Orders;

namespace NexaCart.Infrastructure.Inventory;

internal static class OrderStockExtensions
{
    /// <summary>Does to the stock what a change of the order's status asks for, in the same transaction.</summary>
    public static Task ApplyAsync(
        this IOrderStock stock, OrderStockEffect effect, int orderId, CancellationToken cancellationToken) =>
        effect switch
        {
            OrderStockEffect.Release => stock.ReleaseAsync(orderId, cancellationToken),
            OrderStockEffect.Deduct => stock.DeductAsync(orderId, cancellationToken),
            OrderStockEffect.Restock => stock.RestockAsync(orderId, cancellationToken),
            _ => Task.CompletedTask
        };
}
