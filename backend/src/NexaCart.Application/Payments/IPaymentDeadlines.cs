namespace NexaCart.Application.Payments;

public interface IPaymentDeadlines
{
    /// <summary>
    /// Cancels the online orders that weren't paid in time, so others can buy what they reserved. Returns how many.
    /// </summary>
    Task<int> CancelOverdueAsync(CancellationToken cancellationToken);
}
