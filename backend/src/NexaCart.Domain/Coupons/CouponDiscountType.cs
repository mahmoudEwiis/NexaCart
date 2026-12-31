namespace NexaCart.Domain.Coupons;

public enum CouponDiscountType
{
    /// <summary>A part of the price of the products.</summary>
    Percentage,

    /// <summary>An amount off the products, but never more than they cost.</summary>
    FixedAmount,

    /// <summary>The delivery costs nothing. The products keep their price.</summary>
    FreeShipping
}
