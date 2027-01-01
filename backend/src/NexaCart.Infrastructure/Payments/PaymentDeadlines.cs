using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexaCart.Application.Payments;
using NexaCart.Domain.Orders;
using NexaCart.Infrastructure.Orders;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Payments;

internal sealed partial class PaymentDeadlines(
    ApplicationDbContext db, OrderEffects effects, TimeProvider clock, ILogger<PaymentDeadlines> logger)
    : IPaymentDeadlines
{
    /// <summary>For the history of the order, which only employees see.</summary>
    private const string Note = "Not paid in time";

    public async Task<int> CancelOverdueAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var orderIds = await db.Orders
            .Where(order => order.Status == OrderStatus.Pending && order.ReservationExpiresAt <= now)
            .OrderBy(order => order.CreatedAt)
            .Select(order => order.Id)
            .ToListAsync(cancellationToken);

        var cancelled = 0;
        foreach (var orderId in orderIds)
        {
            try
            {
                // One by one, so an order with a problem doesn't keep the others.
                if (await db.InTransactionAsync(ct => CancelAsync(orderId, ct), cancellationToken))
                {
                    cancelled++;
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                // Somebody else changed it. If it still waits, the next round finds it.
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                LogFailure(logger, exception, orderId);
            }
        }

        return cancelled;
    }

    private async Task<bool> CancelAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await db.LockAsync(PaymentService.LockName(orderId), cancellationToken);
        var order = await db.Orders.SingleAsync(order => order.Id == orderId, cancellationToken);
        if (!order.IsWaitingForPayment)
        {
            return false;
        }

        var effect = order.ChangeStatus(
            OrderStatus.Cancelled, OrderActor.System, userId: null, Note, clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await effects.ApplyAsync(order, effect, cancellationToken);
        return true;
    }

    [LoggerMessage(LogLevel.Error, "Order {OrderId} was not paid in time, but could not be cancelled")]
    private static partial void LogFailure(ILogger logger, Exception exception, Guid orderId);
}
