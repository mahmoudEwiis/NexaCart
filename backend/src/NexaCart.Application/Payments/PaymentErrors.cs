using NexaCart.Application.Common.Exceptions;

namespace NexaCart.Application.Payments;

public static class PaymentErrors
{
    /// <summary>Also used for payments of other customers, so the answer doesn't reveal which ids exist.</summary>
    public static NotFoundException NotFound() => new("payment_not_found", "The payment was not found");

    /// <summary>It is paid in cash, already paid, or cancelled.</summary>
    public static ConflictException NotPayable() =>
        new("order_not_payable", "This order doesn't wait for an online payment");

    public static ConflictException TooLate() =>
        new("payment_time_over", "The time to pay this order is over");

    public static ServiceUnavailableException ProviderUnavailable(Exception? innerException = null) =>
        new("payment_provider_unavailable", "The payment provider can't be reached. Try again soon", innerException);
}
