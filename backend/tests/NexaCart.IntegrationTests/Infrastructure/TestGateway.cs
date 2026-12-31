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

    public bool RefusesRefunds { get; set; }

    public ConcurrentQueue<PaymentSessionRequest> Requests { get; } = new();

    public ConcurrentQueue<PaymentRefundRequest> Refunds { get; } = new();

    public Task<PaymentSession> CreateSessionAsync(PaymentSessionRequest request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);
        return IsDown
            ? throw PaymentErrors.ProviderUnavailable()
            : Task.FromResult(new PaymentSession($"test-{request.Reference:N}", "https://pay.example/session"));
    }

    /// <summary>What it tells when the store asks, by what it calls the payment.</summary>
    public ConcurrentDictionary<string, PaymentNotification> Answers { get; } = new();

    public Task<PaymentNotification?> FindAsync(string providerReference, CancellationToken cancellationToken) =>
        Task.FromResult(Answers.GetValueOrDefault(providerReference));

    public Task<string> RefundAsync(PaymentRefundRequest request, CancellationToken cancellationToken)
    {
        Refunds.Enqueue(request);
        return (IsDown, RefusesRefunds) switch
        {
            (true, _) => throw PaymentErrors.ProviderUnavailable(),
            (_, true) => throw PaymentErrors.RefundRefused(),
            _ => Task.FromResult($"refund-{request.Reference:N}")
        };
    }

    public PaymentNotification? ReadNotification(PaymentWebhook webhook) =>
        webhook.Headers.GetValueOrDefault(SignatureHeader) == Signature
            ? JsonSerializer.Deserialize<PaymentNotification?>(webhook.Body.Span)
            : throw PaymentErrors.InvalidSignature();
}
