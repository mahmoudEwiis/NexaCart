using Microsoft.Extensions.Options;
using NexaCart.Infrastructure.Email;

namespace NexaCart.Infrastructure.Payments;

/// <summary>Addresses in the web application, which the payment pages use.</summary>
internal sealed class PaymentLinks(IOptions<EmailOptions> web)
{
    private readonly string _baseUrl = web.Value.WebBaseUrl.TrimEnd('/');

    /// <summary>Where the customer goes after paying, or not.</summary>
    public string Order(Guid orderId) => $"{_baseUrl}/checkout/payment/{orderId}";

    /// <summary>Where a provider reports what happened. Null when the store has no address that it can reach.</summary>
    public string? Webhook(string provider) => _baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        ? $"{_baseUrl}/api/v1/payments/webhooks/{provider}"
        : null;

    public string FakePage(string providerReference) => $"{_baseUrl}/api/v1/fake-payments/{providerReference}";
}
