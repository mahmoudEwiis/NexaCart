namespace NexaCart.Application.Payments;

/// <summary>The online payments of one customer. Every method only sees that customer's orders.</summary>
public interface IPaymentService
{
    /// <summary>
    /// Returns the page where an order can be paid. While that payment is pending, asking again returns the same page,
    /// even at the same moment.
    /// </summary>
    Task<PaymentResponse> CheckoutAsync(Guid userId, Guid orderId, CancellationToken cancellationToken);

    Task<PaymentResponse> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken);
}
