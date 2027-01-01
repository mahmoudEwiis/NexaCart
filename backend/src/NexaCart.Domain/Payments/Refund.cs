using NexaCart.Domain.Common;

namespace NexaCart.Domain.Payments;

/// <summary>
/// Money that goes back to the customer. It is stored before the provider hears of it, and asked for with the same
/// reference until there is an answer, so it can't get lost or go back twice.
/// </summary>
public sealed class Refund : IAuditable
{
    private Refund()
    {
    }

    public Guid Id { get; private set; }
    public Guid PaymentId { get; private init; }

    /// <summary>The return it belongs to. Null for a cancelled order, or when an employee just gives something back.</summary>
    public Guid? ReturnRequestId { get; private init; }

    /// <summary>What the provider calls the refund on our side.</summary>
    public Guid Reference { get; private init; }

    public decimal Amount { get; private init; }

    /// <summary>Only employees see it.</summary>
    public string Reason { get; private init; } = null!;

    public RefundStatus Status { get; private set; }

    /// <summary>What the provider calls it. Null for cash, or without an answer.</summary>
    public string? ProviderReference { get; private set; }

    /// <summary>Null when the system did it.</summary>
    public Guid? CreatedByUserId { get; private init; }

    /// <summary>When the provider was last asked.</summary>
    public DateTimeOffset LastTriedAt { get; private init; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>Takes the amount from what the payment can still give back.</summary>
    /// <param name="payment">Has to have arrived.</param>
    /// <param name="amount">At most what is left of the payment.</param>
    /// <param name="reason">Why.</param>
    /// <param name="reference">The same for every attempt to make this refund.</param>
    /// <param name="returnRequestId">Null without a return.</param>
    /// <param name="userId">Null when the system does it.</param>
    /// <param name="now">The current time.</param>
    public static Refund Start(
        Payment payment,
        decimal amount,
        string reason,
        Guid reference,
        Guid? returnRequestId,
        Guid? userId,
        DateTimeOffset now)
    {
        payment.TakeBack(amount);
        return new Refund
        {
            PaymentId = payment.Id,
            ReturnRequestId = returnRequestId,
            Reference = reference,
            Amount = amount,
            Reason = reason,
            // An employee hands cash over, and records it afterwards.
            Status = payment.IsCash ? RefundStatus.Completed : RefundStatus.Pending,
            CreatedByUserId = userId,
            LastTriedAt = now
        };
    }

    /// <summary>Does nothing the second time.</summary>
    public void Complete(string? providerReference)
    {
        if (Status == RefundStatus.Pending)
        {
            Status = RefundStatus.Completed;
            ProviderReference = providerReference;
        }
    }

    /// <summary>The payment can give the amount back again. Does nothing the second time.</summary>
    public void Fail(Payment payment)
    {
        if (Status == RefundStatus.Pending)
        {
            Status = RefundStatus.Failed;
            payment.KeepAfterAll(Amount);
        }
    }
}
