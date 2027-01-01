using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Exceptions;
using NexaCart.Application.Payments;
using NexaCart.Domain.Common;
using NexaCart.Domain.Payments;
using NexaCart.Domain.Returns;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Payments;

internal sealed partial class RefundService(
    ApplicationDbContext db,
    PaymentGateways gateways,
    IAuditLog audit,
    TimeProvider clock,
    ILogger<RefundService> logger) : IRefundService
{
    private const string CancelledOrder = "The order was cancelled";

    /// <summary>Longer than a request to a provider takes, so nobody asks while somebody else still waits.</summary>
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(2);

    public async Task<RefundResponse> CreateAsync(
        Guid paymentId, Guid employeeId, Guid idempotencyKey, RefundRequest request, CancellationToken cancellationToken)
    {
        var (id, isNew) = await db.InTransactionAsync(async ct =>
        {
            var payment = await LockAsync(paymentId, ct);
            var existing = await db.Refunds.AsNoTracking()
                .SingleOrDefaultAsync(refund => refund.Reference == idempotencyKey, ct);
            if (existing is not null)
            {
                return existing.PaymentId == paymentId
                    && existing.Amount == request.Amount
                    && existing.ReturnRequestId == request.ReturnRequestId
                        ? (existing.Id, false)
                        : throw PaymentErrors.KeyUsed();
            }

            if (request.ReturnRequestId is { } returnId && !await db.ReturnRequests.AnyAsync(
                stored => stored.Id == returnId
                    && stored.OrderId == payment.OrderId
                    && stored.Status == ReturnStatus.Received,
                ct))
            {
                throw PaymentErrors.ReturnNotReceived();
            }

            var refund = Refund.Start(
                payment,
                request.Amount,
                request.Reason.Trim(),
                idempotencyKey,
                request.ReturnRequestId,
                employeeId,
                clock.GetUtcNow());
            db.Refunds.Add(refund);
            audit.Record(
                AuditActions.PaymentRefunded,
                nameof(Payment),
                paymentId,
                new { payment.OrderId, refund.Amount, refund.Reason, refund.ReturnRequestId });
            await db.SaveChangesAsync(ct);
            return (refund.Id, true);
        }, cancellationToken);

        if (isNew)
        {
            // From here on the refund exists, so an employee who closes the page doesn't stop it.
            await SendAsync(id, isRetry: false, CancellationToken.None);
        }

        return await Read(db.Refunds.Where(refund => refund.Id == id))
            .Select(row => row.Refund)
            .SingleAsync(cancellationToken);
    }

    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        // After a refusal, an employee has to look at it.
        var dueIds = await db.Payments
            .Where(payment => payment.RefundDueAt != null
                && payment.RefundedAmount < payment.Amount
                && !db.Refunds.Any(refund => refund.PaymentId == payment.Id && refund.Status == RefundStatus.Failed))
            .Select(payment => payment.Id)
            .ToListAsync(cancellationToken);
        foreach (var paymentId in dueIds)
        {
            await TryAsync(paymentId, async () =>
            {
                if (await StartDueAsync(paymentId, cancellationToken) is { } refundId)
                {
                    await SendAsync(refundId, isRetry: false, cancellationToken);
                }
            }, cancellationToken);
        }

        var lastTry = clock.GetUtcNow() - RetryAfter;
        var waiting = await db.Refunds
            .Where(refund => refund.Status == RefundStatus.Pending && refund.LastTriedAt < lastTry)
            .Select(refund => new { refund.Id, refund.PaymentId })
            .ToListAsync(cancellationToken);
        foreach (var refund in waiting)
        {
            await TryAsync(refund.PaymentId, async () =>
            {
                // Only one of several servers gets it. While another refund of the payment is on its way, nobody can
                // tell which of them the provider means.
                var claimed = await db.Refunds
                    .Where(stored => stored.Id == refund.Id
                        && stored.Status == RefundStatus.Pending
                        && stored.LastTriedAt < lastTry
                        && !db.Refunds.Any(other => other.PaymentId == stored.PaymentId
                            && other.Id != stored.Id
                            && other.Status == RefundStatus.Pending
                            && other.LastTriedAt >= lastTry))
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(stored => stored.LastTriedAt, clock.GetUtcNow()), cancellationToken);
                if (claimed > 0)
                {
                    await SendAsync(refund.Id, isRetry: true, cancellationToken);
                }
            }, cancellationToken);
        }
    }

    /// <summary>What employees see of refunds, with the payment they belong to.</summary>
    public IQueryable<PaymentRefund> Read(IQueryable<Refund> refunds) =>
        from refund in refunds
        join user in db.Users on refund.CreatedByUserId equals user.Id into users
        from user in users.DefaultIfEmpty()
        orderby refund.CreatedAt
        select new PaymentRefund(refund.PaymentId, new RefundResponse(
            refund.Id,
            refund.ReturnRequestId,
            refund.Amount,
            refund.Reason,
            refund.Status,
            user == null ? null : user.FullName,
            refund.CreatedAt));

    private Task<Guid?> StartDueAsync(Guid paymentId, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async ct =>
        {
            var payment = await LockAsync(paymentId, ct);
            if (payment.Refundable == 0)
            {
                return (Guid?)null;
            }

            var refund = Refund.Start(
                payment,
                payment.Refundable,
                CancelledOrder,
                Guid.NewGuid(),
                returnRequestId: null,
                userId: null,
                clock.GetUtcNow());
            db.Refunds.Add(refund);
            await db.SaveChangesAsync(ct);
            return refund.Id;
        }, cancellationToken);

    /// <summary>
    /// Asks the provider, outside of any transaction, because a slow one must not keep others waiting. Without an
    /// answer the refund stays pending: the money may be on its way.
    /// </summary>
    private async Task SendAsync(Guid refundId, bool isRetry, CancellationToken cancellationToken)
    {
        var found = await (
            from refund in db.Refunds.AsNoTracking()
            join payment in db.Payments on refund.PaymentId equals payment.Id
            where refund.Id == refundId
            select new { Refund = refund, Payment = payment }).SingleAsync(cancellationToken);
        if (found.Refund.Status != RefundStatus.Pending)
        {
            return;
        }

        RefundRetry? retry = null;
        if (isRetry)
        {
            var others = await db.Refunds
                .Where(refund => refund.PaymentId == found.Payment.Id
                    && refund.Id != refundId
                    && refund.Status != RefundStatus.Failed)
                .Select(refund => new { refund.Status, refund.Amount })
                .ToListAsync(cancellationToken);
            retry = new RefundRetry(
                others.Where(refund => refund.Status == RefundStatus.Completed).Sum(refund => refund.Amount),
                others.Where(refund => refund.Status == RefundStatus.Pending).Sum(refund => refund.Amount));
        }

        string? providerReference = null;
        var refused = false;
        try
        {
            providerReference = await gateways.Get(found.Payment.Provider).RefundAsync(
                new PaymentRefundRequest(
                    found.Refund.Reference,
                    found.Payment.TransactionReference,
                    found.Refund.Amount,
                    found.Payment.Currency,
                    retry),
                cancellationToken);
        }
        catch (BusinessRuleException exception)
        {
            LogRefused(logger, exception, refundId, found.Payment.OrderId);
            refused = true;
        }
        catch (ServiceUnavailableException exception)
        {
            LogNoAnswer(logger, exception, refundId, found.Payment.OrderId);
            return;
        }

        await db.InTransactionAsync(async ct =>
        {
            var payment = await LockAsync(found.Payment.Id, ct);
            var refund = await db.Refunds.SingleAsync(refund => refund.Id == refundId, ct);
            if (refused)
            {
                refund.Fail(payment);
            }
            else
            {
                refund.Complete(providerReference);
            }

            await db.SaveChangesAsync(ct);
            return refundId;
        }, CancellationToken.None);
    }

    /// <summary>Two refunds at the same moment have to know of each other.</summary>
    private async Task<Payment> LockAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var orderId = await db.Payments
            .Where(payment => payment.Id == paymentId)
            .Select(payment => (Guid?)payment.OrderId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw PaymentErrors.NotFound();
        await db.LockAsync(PaymentService.LockName(orderId), cancellationToken);
        return await db.Payments.SingleAsync(payment => payment.Id == paymentId, cancellationToken);
    }

    /// <summary>One refund with a problem doesn't keep the others.</summary>
    private async Task TryAsync(Guid paymentId, Func<Task> action, CancellationToken cancellationToken)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailure(logger, exception, paymentId);
        }
    }

    [LoggerMessage(LogLevel.Error, "The provider refused refund {RefundId} of order {OrderId}")]
    private static partial void LogRefused(ILogger logger, Exception exception, Guid refundId, Guid orderId);

    [LoggerMessage(LogLevel.Warning, "No answer about refund {RefundId} of order {OrderId}. It is asked for again")]
    private static partial void LogNoAnswer(ILogger logger, Exception exception, Guid refundId, Guid orderId);

    [LoggerMessage(LogLevel.Error, "Refunding payment {PaymentId} failed")]
    private static partial void LogFailure(ILogger logger, Exception exception, Guid paymentId);
}

internal sealed record PaymentRefund(Guid PaymentId, RefundResponse Refund);
