using NexaCart.Application.Inventory;
using NexaCart.Domain.Orders;
using NexaCart.Infrastructure.Coupons;

namespace NexaCart.Infrastructure.Orders;

/// <summary>Does everything that follows from a new status of an order, whoever changed it.</summary>
internal sealed class OrderEffects(IOrderStock stock, CouponLedger coupons)
{
    /// <summary>Belongs in the transaction of the change, after the order was saved, which locks it.</summary>
    public async Task ApplyAsync(Order order, OrderStockEffect effect, CancellationToken cancellationToken)
    {
        await (effect switch
        {
            OrderStockEffect.Release => stock.ReleaseAsync(order.Id, cancellationToken),
            OrderStockEffect.Deduct => stock.DeductAsync(order.Id, cancellationToken),
            OrderStockEffect.Restock => stock.RestockAsync(order.Id, cancellationToken),
            _ => Task.CompletedTask
        });

        if (order.Status == OrderStatus.Cancelled)
        {
            await coupons.ReleaseAsync(order.Id, cancellationToken);
        }
    }
}
