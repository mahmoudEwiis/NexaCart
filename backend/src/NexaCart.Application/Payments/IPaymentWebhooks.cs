namespace NexaCart.Application.Payments;

/// <summary>A message from a provider, exactly as it arrived, because the signature covers it.</summary>
/// <param name="Body">Not decoded or changed.</param>
/// <param name="Headers">By name, whatever its case.</param>
/// <param name="Query">By name, whatever its case.</param>
public sealed record PaymentWebhook(
    ReadOnlyMemory<byte> Body, IReadOnlyDictionary<string, string> Headers, IReadOnlyDictionary<string, string> Query);

/// <summary>Takes what the providers say. Only they can say that an online order is paid.</summary>
public interface IPaymentWebhooks
{
    /// <summary>
    /// Checks the signature and does what the message says: a payment confirms its order, also when it comes after the
    /// deadline and everything is still there. Otherwise the money has to go back. The same message changes nothing
    /// the second time, even at the same moment.
    /// </summary>
    Task ReceiveAsync(string provider, PaymentWebhook webhook, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the providers about open payments, and does the same with the answers. A message can get lost, and none
    /// arrives on a development machine.
    /// </summary>
    Task AskAsync(CancellationToken cancellationToken);
}
