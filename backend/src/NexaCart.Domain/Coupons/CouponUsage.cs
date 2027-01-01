namespace NexaCart.Domain.Coupons;

/// <summary>An order that has a coupon. It goes away when the order is cancelled, so the coupon can be used again.</summary>
public sealed class CouponUsage
{
    public int Id { get; private set; }
    public required int CouponId { get; init; }
    public required Guid UserId { get; init; }

    /// <summary>An order has at most one coupon.</summary>
    public required int OrderId { get; init; }

    /// <summary>What it took off the products. Zero for free shipping.</summary>
    public required decimal DiscountAmount { get; init; }

    public required DateTimeOffset UsedAt { get; init; }
}
