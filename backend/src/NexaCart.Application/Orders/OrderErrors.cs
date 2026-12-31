using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Orders;

public static class OrderErrors
{
    /// <summary>Also used for orders of other customers, so the answer doesn't reveal which ids exist.</summary>
    public static NotFoundException NotFound() => new("order_not_found", "The order was not found");

    public static BusinessRuleException CartEmpty() => new("cart_empty", "The cart is empty");

    // A request that refers to something unknown breaks a rule: the endpoint itself was found.
    public static BusinessRuleException UnknownAddress() => new("address_not_found", "The address was not found");

    public static BusinessRuleException NoDelivery() =>
        new("no_delivery", "The store doesn't deliver to this governorate");

    public static BusinessRuleException PaymentMethodUnavailable() =>
        new("payment_method_unavailable", "This payment method isn't available yet");

    /// <summary>A coupon can take everything off. There is nothing to send to a payment provider then.</summary>
    public static BusinessRuleException NothingToPay() =>
        new("nothing_to_pay", "This order costs nothing, so it can't be paid online");

    /// <param name="skus">What isn't for sale, or not in this quantity.</param>
    public static ConflictException CartHasProblems(IEnumerable<string> skus) => new(
        "cart_has_problems", $"These can't be ordered as they are: {string.Join(", ", skus)}");

    public static ConflictException Changed(Exception? innerException = null) =>
        new("order_changed", "The order was changed meanwhile. Load it again", innerException);

    public static ConflictException TotalChanged() =>
        new("total_changed", "The total changed, so check it before ordering");
}
