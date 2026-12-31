using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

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

    /// <summary>For the gateways: the provider said no, and asking again won't help.</summary>
    public static BusinessRuleException RefundRefused() =>
        new("refund_refused", "The payment provider refused the refund");

    public static BusinessRuleException ReturnNotReceived() =>
        new("return_not_received", "The order has no such return, or its items didn't arrive yet");

    public static ConflictException KeyUsed() =>
        new("idempotency_key_used", "This key belongs to another refund");

    public static NotFoundException UnknownProvider() =>
        new("payment_provider_not_found", "There is no such payment provider");

    public static UnauthorizedException InvalidSignature() =>
        new("invalid_signature", "The signature is missing or wrong");

    public static ServiceUnavailableException ProviderUnavailable(Exception? innerException = null) =>
        new("payment_provider_unavailable", "The payment provider can't be reached. Try again soon", innerException);
}
