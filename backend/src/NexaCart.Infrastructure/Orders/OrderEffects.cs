using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Inventory;
using NexaCart.Domain.Notifications;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Infrastructure.Coupons;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Orders;

/// <summary>Does everything that follows from a new status of an order, whoever changed it.</summary>
internal sealed class OrderEffects(
    ApplicationDbContext db, IOrderStock stock, CouponLedger coupons, TimeProvider clock)
{
    /// <summary>Belongs in the transaction of the change, after the order was saved, which locks it. Reserving needs its items.</summary>
    public async Task ApplyAsync(Order order, OrderStockEffect effect, CancellationToken cancellationToken)
    {
        await (effect switch
        {
            OrderStockEffect.Release => stock.ReleaseAsync(order.Id, cancellationToken),
            OrderStockEffect.Reserve => stock.ReserveAsync(
                order.Id,
                [.. order.Items.Select(item => new OrderStockItem(item.ProductVariantId, item.Quantity))],
                cancellationToken),
            OrderStockEffect.Deduct => stock.DeductAsync(order.Id, cancellationToken),
            OrderStockEffect.Restock => stock.RestockAsync(order.Id, cancellationToken),
            _ => Task.CompletedTask
        });

        if (effect == OrderStockEffect.Reserve && order.CouponCode is not null)
        {
            await coupons.RedeemAgainAsync(
                order.CouponCode, order.UserId, order.Id, order.DiscountTotal, cancellationToken);
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            await coupons.ReleaseAsync(order.Id, cancellationToken);
            await EndPaymentsAsync(order.Id, cancellationToken);
        }

        db.Notifications.Add(Notification.About(order, clock.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Nobody has to pay a cancelled order, and who already did gets the money back.</summary>
    private async Task EndPaymentsAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await db.Payments
            .Where(payment => payment.OrderId == orderId && payment.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(payment => payment.Status, PaymentStatus.Failed)
                    .SetProperty(payment => payment.UpdatedAt, now),
                cancellationToken);
        await db.Payments
            .Where(payment => payment.OrderId == orderId
                && payment.Status == PaymentStatus.Paid
                && payment.RefundDueAt == null)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(payment => payment.RefundDueAt, now)
                    .SetProperty(payment => payment.UpdatedAt, now),
                cancellationToken);
    }
}
