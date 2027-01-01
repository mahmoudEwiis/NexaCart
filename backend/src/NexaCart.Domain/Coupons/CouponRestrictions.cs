namespace NexaCart.Domain.Coupons;

/// <summary>A product that a coupon is for.</summary>
public sealed class CouponProduct
{
    public int CouponId { get; private set; }
    public required Guid ProductId { get; init; }
}

/// <summary>A category that a coupon is for.</summary>
public sealed class CouponCategory
{
    public int CouponId { get; private set; }
    public required Guid CategoryId { get; init; }
}
