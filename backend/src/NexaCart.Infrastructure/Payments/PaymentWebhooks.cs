using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexaCart.Application.Payments;
using NexaCart.Domain.Common;
using NexaCart.Domain.Payments;
using NexaCart.Infrastructure.Orders;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Payments;

internal sealed partial class PaymentWebhooks(
    ApplicationDbContext db,
    PaymentGateways gateways,
    OrderEffects effects,
    TimeProvider clock,
    ILogger<PaymentWebhooks> logger) : IPaymentWebhooks
{
    /// <summary>Somebody can change the order at the same moment, but not again and again.</summary>
    private const int MaxAttempts = 5;

    /// <summary>A customer can finish shortly after the deadline. Then the money may have to go back.</summary>
    private static readonly TimeSpan AskAfterDeadline = TimeSpan.FromHours(1);

    private enum Result
    {
        Done,
        Repeated,
        WrongAmount,
        PaidTwice,
        RefundDue
    }

    public async Task ReceiveAsync(string provider, PaymentWebhook webhook, CancellationToken cancellationToken)
    {
        var gateway = gateways.Find(provider) ?? throw PaymentErrors.UnknownProvider();
        if (gateway.ReadNotification(webhook) is { } notification)
        {
            await TakeAsync(gateway, notification, cancellationToken);
        }
    }

    public async Task AskAsync(CancellationToken cancellationToken)
    {
        // After a refusal, the customer can still try again on the page of the provider.
        var since = clock.GetUtcNow() - AskAfterDeadline;
        var open = await db.Payments
            .Where(payment => (payment.Status == PaymentStatus.Pending || payment.Status == PaymentStatus.Failed)
                && payment.ProviderReference != null
                && payment.ExpiresAt > since)
            .OrderBy(payment => payment.CreatedAt)
            .Select(payment => new { payment.OrderId, payment.Provider, payment.ProviderReference })
            .ToListAsync(cancellationToken);
        foreach (var payment in open)
        {
            try
            {
                var gateway = gateways.Get(payment.Provider);
                if (await gateway.FindAsync(payment.ProviderReference!, cancellationToken) is { } notification)
                {
                    await TakeAsync(gateway, notification, cancellationToken);
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // One payment with a problem doesn't keep the others.
                LogNoAnswer(logger, exception, payment.OrderId);
            }
            finally
            {
                // What a failed attempt changed must not be saved with the next one.
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task TakeAsync(
        IPaymentGateway gateway, PaymentNotification notification, CancellationToken cancellationToken)
    {
        var orderId = await db.Payments
            .Where(payment => payment.Provider == gateway.Name
                && payment.Reference == notification.Reference
                && (notification.ProviderReference == null
                    || payment.ProviderReference == notification.ProviderReference))
            .Select(payment => (Guid?)payment.OrderId)
            .SingleOrDefaultAsync(cancellationToken);
        if (orderId is null)
        {
            // Sending it again wouldn't help, so the provider gets a normal answer.
            LogUnknownPayment(logger, gateway.Name, notification.EventId, notification.Reference);
            return;
        }

        var result = await SettleAsync(orderId.Value, gateway.Name, notification, cancellationToken);
        switch (result)
        {
            case Result.WrongAmount:
                LogWrongAmount(logger, orderId.Value, notification.EventId, notification.Amount, notification.Currency);
                break;
            case Result.PaidTwice:
                LogPaidTwice(logger, orderId.Value, notification.EventId, notification.TransactionReference);
                break;
            case Result.RefundDue:
                LogRefundDue(logger, orderId.Value, notification.EventId);
                break;
        }
    }

    private async Task<Result> SettleAsync(
        Guid orderId, string provider, PaymentNotification notification, CancellationToken cancellationToken)
    {
        var confirm = true;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await db.InTransactionAsync(
                    ct => SettleOnceAsync(orderId, provider, notification, confirm, ct), cancellationToken);
            }
            catch (ExpectedException) when (confirm)
            {
                // The payment is late, and others have the stock or the coupon now. Nothing was saved, so start again.
                confirm = false;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                // The customer or an employee changed the order. It may not want the money any more.
            }
        }
    }

    /// <param name="orderId">What the payment is for.</param>
    /// <param name="provider">Who sent the message.</param>
    /// <param name="notification">What it says.</param>
    /// <param name="confirm">False when the order can't be fulfilled, so the money has to go back.</param>
    /// <param name="cancellationToken">Stops the queries.</param>
    private async Task<Result> SettleOnceAsync(
        Guid orderId,
        string provider,
        PaymentNotification notification,
        bool confirm,
        CancellationToken cancellationToken)
    {
        await db.LockAsync(PaymentService.LockName(orderId), cancellationToken);
        if (await db.PaymentEvents.AnyAsync(
            stored => stored.Provider == provider && stored.ProviderEventId == notification.EventId, cancellationToken))
        {
            return Result.Repeated;
        }

        var now = clock.GetUtcNow();
        var payment = await db.Payments.SingleAsync(
            payment => payment.Provider == provider && payment.Reference == notification.Reference, cancellationToken);
        db.PaymentEvents.Add(new PaymentEvent
        {
            PaymentId = payment.Id,
            Provider = provider,
            ProviderEventId = notification.EventId,
            Outcome = notification.Outcome,
            Amount = notification.Amount,
            Currency = notification.Currency,
            TransactionReference = notification.TransactionReference,
            ReceivedAt = now
        });

        var result = Result.Done;
        if (notification.Outcome == PaymentStatus.Failed)
        {
            payment.Fail();
        }
        else if (notification.Amount != payment.Amount || notification.Currency != payment.Currency)
        {
            result = Result.WrongAmount;
        }
        else if (payment.Status == PaymentStatus.Paid)
        {
            result = payment.TransactionReference == notification.TransactionReference ? Result.Done : Result.PaidTwice;
        }
        else
        {
            return await PayAsync(orderId, payment, notification.TransactionReference, confirm, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return result;
    }

    private async Task<Result> PayAsync(
        Guid orderId,
        Payment payment,
        string? transactionReference,
        bool confirm,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var order = await db.Orders
            .Include(order => order.Items)
            .Include(order => order.History.OrderBy(step => step.CreatedAt))
            .AsSplitQuery()
            .SingleAsync(order => order.Id == orderId, cancellationToken);
        payment.MarkPaid(transactionReference, now);
        if (!confirm || !order.CanBePaidOnline)
        {
            payment.RequireRefund(now);
            await db.SaveChangesAsync(cancellationToken);
            return Result.RefundDue;
        }

        var effect = order.ConfirmPayment(now);
        await db.SaveChangesAsync(cancellationToken);
        await effects.ApplyAsync(order, effect, cancellationToken);
        return Result.Done;
    }

    [LoggerMessage(LogLevel.Warning, "Asking about the payment of order {OrderId} failed. It is asked again")]
    private static partial void LogNoAnswer(ILogger logger, Exception exception, Guid orderId);

    [LoggerMessage(LogLevel.Error, "{Provider} sent event {EventId} about an unknown payment {Reference}")]
    private static partial void LogUnknownPayment(ILogger logger, string provider, string eventId, Guid reference);

    [LoggerMessage(LogLevel.Error,
        "Order {OrderId} was not confirmed: event {EventId} says that {Amount} {Currency} was paid")]
    private static partial void LogWrongAmount(
        ILogger logger, Guid orderId, string eventId, decimal amount, string currency);

    [LoggerMessage(LogLevel.Error,
        "Order {OrderId} was paid twice: event {EventId} has another transaction, {TransactionReference}")]
    private static partial void LogPaidTwice(
        ILogger logger, Guid orderId, string eventId, string? transactionReference);

    [LoggerMessage(LogLevel.Warning,
        "Order {OrderId} can't take its payment any more, so it has to be refunded (event {EventId})")]
    private static partial void LogRefundDue(ILogger logger, Guid orderId, string eventId);
}
