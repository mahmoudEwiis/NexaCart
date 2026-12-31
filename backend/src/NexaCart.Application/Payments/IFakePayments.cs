using NexaCart.Domain.Payments;

namespace NexaCart.Application.Payments;

public sealed record FakePayment(string OrderNumber, decimal Amount, string Currency, PaymentStatus Status);

/// <summary>What happens on the page of the fake provider. Nothing is found while another provider is used.</summary>
public interface IFakePayments
{
    Task<FakePayment> GetAsync(string providerReference, CancellationToken cancellationToken);

    /// <summary>Sends the store a signed message, like a real provider. Returns where the customer goes next.</summary>
    Task<string> CompleteAsync(string providerReference, bool succeeds, CancellationToken cancellationToken);
}
