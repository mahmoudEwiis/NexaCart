using NexaCart.Application.Common.Exceptions;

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

/// <summary>A company that takes online payments. Everything that only one of them does stays behind this.</summary>
public interface IPaymentGateway
{
    /// <summary>Stored with every payment, and used in the settings.</summary>
    string Name { get; }

    /// <exception cref="ServiceUnavailableException">The provider didn't answer, or refused.</exception>
    Task<PaymentSession> CreateSessionAsync(PaymentSessionRequest request, CancellationToken cancellationToken);
}
