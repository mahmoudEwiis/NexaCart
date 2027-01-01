using System.Text.Json.Serialization;
using NexaCart.Domain.Payments;

namespace NexaCart.Application.Payments;

public static class PaymentRules
{
    public const int ProviderMaxLength = 20;
    public const int ProviderReferenceMaxLength = 200;
    public const int RefundReasonMaxLength = 500;
    public const int EventIdMaxLength = 200;
    public const int CheckoutUrlMaxLength = 2000;
}

/// <summary>The amount is not a part of it: it is always the total of the order.</summary>
public sealed record PaymentCheckoutRequest([property: JsonRequired] Guid OrderId);

/// <param name="Id">Of the payment, not of the order.</param>
/// <param name="OrderId">What it pays for.</param>
/// <param name="Status">Only the provider decides it.</param>
/// <param name="Amount">The total of the order.</param>
/// <param name="Currency">Such as EGP.</param>
/// <param name="CheckoutUrl">Where to pay. Null when it can't be paid any more.</param>
/// <param name="ExpiresAt">When the order stops waiting for it. Null for cash.</param>
public sealed record PaymentResponse(
    Guid Id,
    Guid OrderId,
    PaymentStatus Status,
    decimal Amount,
    string Currency,
    string? CheckoutUrl,
    DateTimeOffset? ExpiresAt);
