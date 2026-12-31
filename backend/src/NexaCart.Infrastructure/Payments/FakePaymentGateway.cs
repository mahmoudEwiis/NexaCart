using Microsoft.Extensions.Options;
using NexaCart.Application.Payments;
using NexaCart.Infrastructure.Email;

namespace NexaCart.Infrastructure.Payments;

/// <summary>Takes no money. Lets developers go through the whole payment without an account at a real provider.</summary>
internal sealed class FakePaymentGateway(IOptions<EmailOptions> web) : IPaymentGateway
{
    public const string GatewayName = "Fake";

    public string Name => GatewayName;

    /// <summary>The same reference always gets the same session, as with a real provider.</summary>
    public Task<PaymentSession> CreateSessionAsync(
        PaymentSessionRequest request, CancellationToken cancellationToken)
    {
        var reference = $"fake_{request.Reference:N}";
        return Task.FromResult(new PaymentSession(
            reference, $"{web.Value.WebBaseUrl.TrimEnd('/')}/api/v1/fake-payments/{reference}"));
    }
}
