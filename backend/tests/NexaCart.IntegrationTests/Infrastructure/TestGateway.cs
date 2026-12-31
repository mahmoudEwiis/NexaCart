using System.Collections.Concurrent;
using System.Text.Json;
using NexaCart.Application.Payments;

namespace NexaCart.IntegrationTests.Infrastructure;

/// <summary>A payment provider that does what a test wants.</summary>
internal sealed class TestGateway : IPaymentGateway
{
    public const string SignatureHeader = "X-Test-Signature";
    public const string Signature = "valid";

    public string Name => "Test";

    public bool IsDown { get; set; }

    public ConcurrentQueue<PaymentSessionRequest> Requests { get; } = new();

    public Task<PaymentSession> CreateSessionAsync(PaymentSessionRequest request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);
        return IsDown
            ? throw PaymentErrors.ProviderUnavailable()
            : Task.FromResult(new PaymentSession($"test-{request.Reference:N}", "https://pay.example/session"));
    }

    public PaymentNotification? ReadNotification(PaymentWebhook webhook) =>
        webhook.Headers.GetValueOrDefault(SignatureHeader) == Signature
            ? JsonSerializer.Deserialize<PaymentNotification?>(webhook.Body.Span)
            : throw PaymentErrors.InvalidSignature();
}
