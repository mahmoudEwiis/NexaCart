using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Coupons;

/// <summary>What employees do with coupons. They are turned off instead of deleted, because old orders have them.</summary>
public interface ICouponService
{
    Task<PagedResult<CouponSummary>> GetAllAsync(CouponsQuery query, CancellationToken cancellationToken);

    Task<CouponResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Returns the orders that have the coupon, without the cancelled ones.</summary>
    Task<PagedResult<CouponUsageResponse>> GetUsagesAsync(
        Guid id, CouponUsagesQuery query, CancellationToken cancellationToken);

    Task<CouponResponse> CreateAsync(CouponRequest request, CancellationToken cancellationToken);

    /// <summary>Only matters for orders from now on.</summary>
    Task<CouponResponse> UpdateAsync(Guid id, CouponRequest request, CancellationToken cancellationToken);
}
