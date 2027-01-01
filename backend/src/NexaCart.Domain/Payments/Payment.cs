using NexaCart.Domain.Common;

namespace NexaCart.Domain.Payments;

/// <summary>
/// Money for an order: an attempt to pay online, or collected cash. An order has at most one that is pending. It is
/// stored before the provider hears of it, so no payment can arrive that the store doesn't know.
/// </summary>
public sealed class Payment : IAuditable
{
    /// <summary>The store sells in Egyptian pounds only.</summary>
    public const string EgyptianPound = "EGP";

    /// <summary>The provider of money that a carrier or an employee took.</summary>
    public const string Cash = "Cash";

    private Payment()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private init; }

    /// <summary>What the provider calls the payment on our side. The same every time we ask for its session.</summary>
    public Guid Reference { get; private init; }

    /// <summary>The name of the payment gateway, or Cash.</summary>
    public string Provider { get; private init; } = null!;

    public decimal Amount { get; private init; }
    public string Currency { get; private init; } = null!;
    public PaymentStatus Status { get; private set; }

    /// <summary>What the provider calls it. Null until the provider answered.</summary>
    public string? ProviderReference { get; private set; }

    /// <summary>The page of the provider where the customer pays. Null until the provider answered.</summary>
    public string? CheckoutUrl { get; private set; }

    /// <summary>What the provider calls the money that moved. A refund needs it.</summary>
    public string? TransactionReference { get; private set; }

    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>Since when the money has to go back, because the order can't have it. Null when it doesn't.</summary>
    public DateTimeOffset? RefundDueAt { get; private set; }

    /// <summary>What went back, and what is on its way back.</summary>
    public decimal RefundedAmount { get; private set; }

    /// <summary>When the order stops waiting for it. Null for cash, which is here already.</summary>
    public DateTimeOffset? ExpiresAt { get; private init; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    public bool IsCash => Provider == Cash;

    /// <summary>What can still go back.</summary>
    public decimal Refundable => Status == PaymentStatus.Paid ? Amount - RefundedAmount : 0;

    public bool HasSession => ProviderReference is not null;

    public static Payment Start(Guid orderId, string provider, decimal amount, DateTimeOffset expiresAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        return new Payment
        {
            OrderId = orderId,
            Reference = Guid.NewGuid(),
            Provider = provider,
            Amount = amount,
            Currency = EgyptianPound,
            Status = PaymentStatus.Pending,
            ExpiresAt = expiresAt
        };
    }

    /// <summary>Records cash that the store received.</summary>
    public static Payment Collect(Guid orderId, decimal amount, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        return new Payment
        {
            OrderId = orderId,
            Reference = Guid.NewGuid(),
            Provider = Cash,
            Amount = amount,
            Currency = EgyptianPound,
            Status = PaymentStatus.Paid,
            PaidAt = now
        };
    }

    /// <summary>Keeps the first session, because a customer may already be paying there.</summary>
    public void OpenSession(string providerReference, string checkoutUrl)
    {
        if (HasSession)
        {
            return;
        }

        ProviderReference = providerReference;
        CheckoutUrl = checkoutUrl;
    }

    /// <summary>Money that arrived counts, whatever we heard before.</summary>
    public void MarkPaid(string? transactionReference, DateTimeOffset now)
    {
        Status = PaymentStatus.Paid;
        TransactionReference = transactionReference;
        PaidAt = now;
    }

    /// <summary>Changes nothing when it is already paid, because messages can arrive in any order.</summary>
    public void Fail()
    {
        if (Status == PaymentStatus.Pending)
        {
            Status = PaymentStatus.Failed;
        }
    }

    public void RequireRefund(DateTimeOffset now)
    {
        if (Status != PaymentStatus.Paid)
        {
            throw new InvalidOperationException("Only a payment that arrived can go back.");
        }

        RefundDueAt ??= now;
    }

    internal void TakeBack(decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        if (Status != PaymentStatus.Paid)
        {
            throw new InvalidStateException("payment_not_refundable", "This payment never arrived");
        }

        if (amount > Refundable)
        {
            throw new BusinessRuleException("refund_too_high", "This is more than what is left of the payment");
        }

        RefundedAmount += amount;
    }

    internal void KeepAfterAll(decimal amount) => RefundedAmount -= amount;
}
