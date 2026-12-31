using NexaCart.Domain.Common;

namespace NexaCart.Domain.Payments;

/// <summary>
/// One attempt to pay an order online. An order has at most one that is pending. It is stored before the provider hears
/// of it, so no payment can arrive that the store doesn't know.
/// </summary>
public sealed class Payment : IAuditable
{
    /// <summary>The store sells in Egyptian pounds only.</summary>
    public const string EgyptianPound = "EGP";

    private Payment()
    {
    }

    public int Id { get; private set; }

    public int OrderId { get; private init; }

    /// <summary>What the provider calls the payment on our side. The same every time we ask for its session.</summary>
    public Guid Reference { get; private init; }

    /// <summary>The name of the payment gateway.</summary>
    public string Provider { get; private init; } = null!;

    public decimal Amount { get; private init; }
    public string Currency { get; private init; } = null!;
    public PaymentStatus Status { get; private init; }

    /// <summary>What the provider calls it. Null until the provider answered.</summary>
    public string? ProviderReference { get; private set; }

    /// <summary>The page of the provider where the customer pays. Null until the provider answered.</summary>
    public string? CheckoutUrl { get; private set; }

    /// <summary>When the order stops waiting for it.</summary>
    public DateTimeOffset ExpiresAt { get; private init; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    public bool HasSession => ProviderReference is not null;

    public static Payment Start(int orderId, string provider, decimal amount, DateTimeOffset expiresAt)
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
}
