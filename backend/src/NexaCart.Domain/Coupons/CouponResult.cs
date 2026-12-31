namespace NexaCart.Domain.Coupons;

/// <summary>Why a coupon does nothing for an order.</summary>
public enum CouponProblem
{
    Inactive,
    NotStarted,
    Expired,
    UsedUp,

    /// <summary>This customer used it as often as one customer can.</summary>
    CustomerLimitReached,

    /// <summary>It is for other products.</summary>
    NoMatchingItems,

    /// <summary>The products cost too little together.</summary>
    MinimumNotReached
}

/// <summary>All the pieces of one product in a cart or an order.</summary>
/// <param name="ProductId">The product, not the variant.</param>
/// <param name="CategoryIds">Those of the product, and all the categories above them.</param>
/// <param name="Total">What they cost without the coupon.</param>
public sealed record CouponItem(int ProductId, IReadOnlyCollection<int> CategoryIds, decimal Total);

/// <summary>What a coupon does for an order.</summary>
/// <param name="Problem">Null when it can be used. Otherwise there is no discount.</param>
/// <param name="Discount">Comes off the products, before the delivery is added.</param>
/// <param name="FreeShipping">Whether the delivery costs nothing.</param>
public sealed record CouponResult(CouponProblem? Problem, decimal Discount, bool FreeShipping);
