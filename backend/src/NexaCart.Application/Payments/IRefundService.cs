namespace NexaCart.Application.Payments;

/// <summary>Gives money back. All refunds of a payment together are never more than what was paid.</summary>
public interface IRefundService
{
    /// <summary>
    /// Gives back a part of a payment, or all of it. The same key always means the same refund. The provider can still
    /// refuse it, or not answer: then it is asked again later.
    /// </summary>
    Task<RefundResponse> CreateAsync(
        Guid paymentId, Guid employeeId, Guid idempotencyKey, RefundRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Refunds what customers paid for orders that were cancelled, and asks again about refunds without an answer.
    /// </summary>
    Task ProcessAsync(CancellationToken cancellationToken);
}
