using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;
using NexaCart.Domain.Payments;

namespace NexaCart.Application.Payments;

/// <summary>What a provider needs to let somebody pay.</summary>
/// <param name="Reference">Ours. Asking again with the same one must never make the customer pay twice.</param>
/// <param name="Amount">In the currency, not in its hundredths.</param>
/// <param name="Currency">Such as EGP.</param>
/// <param name="OrderNumber">What the customer calls the order.</param>
/// <param name="Customer">Who pays.</param>
/// <param name="ReturnUrl">Where the customer goes afterwards. Coming back there proves nothing.</param>
/// <param name="ExpiresAt">Nobody should be able to pay after this.</param>
public sealed record PaymentSessionRequest(
    Guid Reference,
    decimal Amount,
    string Currency,
    string OrderNumber,
    PayingCustomer Customer,
    string ReturnUrl,
    DateTimeOffset ExpiresAt);

public sealed record PayingCustomer(string FullName, string? Email, string PhoneNumber);

/// <param name="ProviderReference">What the provider calls the payment.</param>
/// <param name="CheckoutUrl">The page where the customer pays. Card details never pass through the store.</param>
public sealed record PaymentSession(string ProviderReference, string CheckoutUrl);

/// <summary>What a provider says about a payment, once its signature was checked.</summary>
/// <param name="EventId">The same when the provider sends the message again, and different for any other.</param>
/// <param name="Reference">Ours, from the session.</param>
/// <param name="Outcome">Paid or Failed.</param>
/// <param name="Amount">In the currency, not in its hundredths.</param>
/// <param name="Currency">Such as EGP.</param>
/// <param name="TransactionReference">What the provider calls the money that moved.</param>
/// <param name="ProviderReference">
/// What the provider calls the payment. For providers that don't sign our reference: a customer could put the reference
/// of another order into a signed message.
/// </param>
public sealed record PaymentNotification(
    string EventId,
    Guid Reference,
    PaymentStatus Outcome,
    decimal Amount,
    string Currency,
    string? TransactionReference,
    string? ProviderReference = null);

/// <param name="Reference">Ours. Asking again with the same one must never give the money back twice.</param>
/// <param name="TransactionReference">What the provider calls the money that arrived.</param>
/// <param name="Amount">In the currency, not in its hundredths. Can be a part of the payment.</param>
/// <param name="Currency">Such as EGP.</param>
/// <param name="Retry">Null the first time. For providers that don't know our reference.</param>
public sealed record PaymentRefundRequest(
    Guid Reference, string? TransactionReference, decimal Amount, string Currency, RefundRetry? Retry = null);

/// <summary>What the store knows of the other refunds of a payment, when it asks for one again.</summary>
/// <param name="Refunded">What the provider confirmed.</param>
/// <param name="Waiting">What has no answer either.</param>
public sealed record RefundRetry(decimal Refunded, decimal Waiting);

/// <summary>A company that takes online payments. Everything that only one of them does stays behind this.</summary>
public interface IPaymentGateway
{
    /// <summary>Stored with every payment, and used in the settings.</summary>
    string Name { get; }

    /// <exception cref="ServiceUnavailableException">The provider didn't answer, or refused.</exception>
    Task<PaymentSession> CreateSessionAsync(PaymentSessionRequest request, CancellationToken cancellationToken);

    /// <summary>Checks who sent a message before believing it. Returns null when it says nothing about a payment.</summary>
    /// <exception cref="UnauthorizedException">The signature is missing or wrong.</exception>
    PaymentNotification? ReadNotification(PaymentWebhook webhook);

    /// <summary>
    /// Asks what happened to a payment, in case a message got lost. Returns null when there is nothing to tell yet.
    /// </summary>
    /// <exception cref="ServiceUnavailableException">The provider didn't answer.</exception>
    Task<PaymentNotification?> FindAsync(string providerReference, CancellationToken cancellationToken);

    /// <summary>Gives money back. Returns what the provider calls the refund.</summary>
    /// <exception cref="BusinessRuleException">The provider refused, so nothing went back.</exception>
    /// <exception cref="ServiceUnavailableException">Nobody knows whether it worked. It is asked for again.</exception>
    Task<string> RefundAsync(PaymentRefundRequest request, CancellationToken cancellationToken);
}
