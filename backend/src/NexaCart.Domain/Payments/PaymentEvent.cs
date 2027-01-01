namespace NexaCart.Domain.Payments;

/// <summary>What a provider told us about a payment. Each message counts once, however often it is sent.</summary>
public sealed class PaymentEvent
{
    public Guid Id { get; private set; }
    public required Guid PaymentId { get; init; }
    public required string Provider { get; init; }

    /// <summary>The provider's name for this message.</summary>
    public required string ProviderEventId { get; init; }

    /// <summary>Paid or Failed.</summary>
    public required PaymentStatus Outcome { get; init; }

    /// <summary>What the provider says it took, which should be the amount of the payment.</summary>
    public required decimal Amount { get; init; }

    public required string Currency { get; init; }

    /// <summary>The provider's name for the money that moved.</summary>
    public string? TransactionReference { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }
}
