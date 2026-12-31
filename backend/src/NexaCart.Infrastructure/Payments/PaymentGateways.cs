using Microsoft.Extensions.Options;
using NexaCart.Application.Payments;

namespace NexaCart.Infrastructure.Payments;

/// <summary>Finds a gateway. Older payments can belong to another one than new payments.</summary>
internal sealed class PaymentGateways(IEnumerable<IPaymentGateway> gateways, IOptions<PaymentOptions> options)
{
    /// <summary>Takes the new payments. Null when customers can't pay online.</summary>
    public IPaymentGateway? Active =>
        string.IsNullOrEmpty(options.Value.Provider) ? null : Get(options.Value.Provider);

    /// <summary>For names from outside, whatever their case. Null when there is no such gateway.</summary>
    public IPaymentGateway? Find(string name) =>
        gateways.SingleOrDefault(gateway => gateway.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public IPaymentGateway Get(string name) => gateways.Single(gateway => gateway.Name == name);
}
