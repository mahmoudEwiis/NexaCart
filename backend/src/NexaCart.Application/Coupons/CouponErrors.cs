using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Coupons;

public static class CouponErrors
{
    public static NotFoundException NotFound() => new("coupon_not_found", "The coupon was not found");

    public static ConflictException CodeTaken(Exception? innerException = null) =>
        new("coupon_code_taken", "A coupon with this code already exists", innerException);

    // A request that refers to something unknown breaks a rule: the address itself was found.
    public static BusinessRuleException UnknownProduct() => new("product_not_found", "A product was not found");

    public static BusinessRuleException UnknownCategory() => new("category_not_found", "A category was not found");
}
