using NexaCart.Application.Common.Models;
using NexaCart.Domain.Coupons;

namespace NexaCart.Application.Coupons;

/// <summary>What employees do with coupons. One that orders have is turned off instead of deleted.</summary>
public interface ICouponService
{
    Task<PagedResult<CouponSummary>> GetAllAsync(CouponsQuery query, CancellationToken cancellationToken);

    /// <summary>Returns how many coupons match in each state.</summary>
    Task<IReadOnlyDictionary<CouponState, int>> CountAsync(
        CouponCountsQuery query, CancellationToken cancellationToken);

    Task<CouponResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Returns the orders that have the coupon, without the cancelled ones.</summary>
    Task<PagedResult<CouponUsageResponse>> GetUsagesAsync(
        Guid id, CouponUsagesQuery query, CancellationToken cancellationToken);

    Task<CouponResponse> CreateAsync(CouponRequest request, CancellationToken cancellationToken);

    /// <summary>Only matters for orders from now on.</summary>
    Task<CouponResponse> UpdateAsync(Guid id, CouponRequest request, CancellationToken cancellationToken);

    /// <summary>Turns a coupon on or off, and leaves the rest as it is.</summary>
    Task<CouponResponse> SetStatusAsync(Guid id, CouponStatusRequest request, CancellationToken cancellationToken);

    /// <summary>Deletes a coupon that no order has.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
