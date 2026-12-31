namespace NexaCart.Domain.Coupons;

/// <summary>Whether a coupon works at some moment, whoever uses it and whatever they buy.</summary>
public enum CouponState
{
    Active,

    /// <summary>An employee turned it off.</summary>
    Inactive,

    /// <summary>It starts later.</summary>
    Scheduled,
    Expired,

    /// <summary>It was used as often as it can be.</summary>
    UsedUp
}
