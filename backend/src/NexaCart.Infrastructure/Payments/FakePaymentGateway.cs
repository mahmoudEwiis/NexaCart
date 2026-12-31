using System.Security.Cryptography;
using System.Text.Json;
using NexaCart.Application.Payments;

namespace NexaCart.Infrastructure.Payments;

/// <summary>Takes no money. Lets developers go through the whole payment without an account at a real provider.</summary>
internal sealed class FakePaymentGateway(PaymentLinks links) : IPaymentGateway
{
    public const string GatewayName = "Fake";
    private const string SignatureHeader = "X-Fake-Signature";

    // Never leaves the process, so nobody else can say that something was paid.
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);

    public string Name => GatewayName;

    /// <summary>The same reference always gets the same session, as with a real provider.</summary>
    public Task<PaymentSession> CreateSessionAsync(
        PaymentSessionRequest request, CancellationToken cancellationToken)
    {
        var reference = $"fake_{request.Reference:N}";
        return Task.FromResult(new PaymentSession(reference, links.FakePage(reference)));
    }

    public PaymentNotification? ReadNotification(PaymentWebhook webhook)
    {
        var expected = Convert.ToHexString(HMACSHA256.HashData(_key, webhook.Body.Span));
        if (!webhook.Headers.TryGetValue(SignatureHeader, out var signature)
            || !CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(signature), System.Text.Encoding.UTF8.GetBytes(expected)))
        {
            throw PaymentErrors.InvalidSignature();
        }

        return JsonSerializer.Deserialize<PaymentNotification>(webhook.Body.Span);
    }

    /// <summary>Its messages can't get lost.</summary>
    public Task<PaymentNotification?> FindAsync(string providerReference, CancellationToken cancellationToken) =>
        Task.FromResult<PaymentNotification?>(null);

    public Task<string> RefundAsync(PaymentRefundRequest request, CancellationToken cancellationToken) =>
        Task.FromResult($"refund_{request.Reference:N}");

    /// <summary>Makes the message that a real provider would send.</summary>
    public PaymentWebhook Sign(PaymentNotification notification)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(notification);
        return new PaymentWebhook(
            body,
            new Dictionary<string, string> { [SignatureHeader] = Convert.ToHexString(HMACSHA256.HashData(_key, body)) },
            new Dictionary<string, string>());
    }
}
