using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;
using NexaCart.Domain.Coupons;

namespace NexaCart.Application.Coupons;

public static class CouponErrors
{
    public static NotFoundException NotFound() => new("coupon_not_found", "The coupon was not found");

    public static ConflictException CodeTaken(Exception? innerException = null) =>
        new("coupon_code_taken", "A coupon with this code already exists", innerException);

    public static ConflictException HasOrders(Exception? innerException = null) =>
        new("coupon_has_orders", "Orders have this coupon. Turn it off instead", innerException);

    /// <summary>What customers see when they type a code that no coupon has.</summary>
    public static BusinessRuleException UnknownCode() => new("coupon_not_found", "There is no coupon with this code");

    public static BusinessRuleException NotUsable(CouponProblem problem) => problem switch
    {
        CouponProblem.Inactive => new("coupon_inactive", "The coupon can't be used at the moment"),
        CouponProblem.NotStarted => new("coupon_not_started", "The coupon can't be used yet"),
        CouponProblem.Expired => new("coupon_expired", "The coupon has expired"),
        CouponProblem.UsedUp => new("coupon_used_up", "The coupon was used as often as it can be"),
        CouponProblem.CustomerLimitReached => new(
            "coupon_customer_limit", "You used this coupon as often as one customer can"),
        CouponProblem.NoMatchingItems => new("coupon_no_matching_items", "The coupon is for other products"),
        CouponProblem.MinimumNotReached => new("coupon_minimum", "The products cost too little for this coupon"),
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, "Unknown problem.")
    };

    // A request that refers to something unknown breaks a rule: the address itself was found.
    public static BusinessRuleException UnknownProduct() => new("product_not_found", "A product was not found");

    public static BusinessRuleException UnknownCategory() => new("category_not_found", "A category was not found");
}
