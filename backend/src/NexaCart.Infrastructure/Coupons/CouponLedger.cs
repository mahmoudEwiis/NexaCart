using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Carts;
using NexaCart.Application.Coupons;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Coupons;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Coupons;

/// <summary>What a code does for some items at this moment.</summary>
/// <param name="Coupon">Null when no coupon has the code.</param>
/// <param name="Result">What it does for all of them.</param>
/// <param name="Shares">The part of the discount that each item gets, in the order of the items.</param>
internal sealed record AppliedCoupon(Coupon? Coupon, CouponResult Result, IReadOnlyList<decimal> Shares);

/// <summary>Works out coupons for carts, and counts the orders that have them.</summary>
internal sealed class CouponLedger(ApplicationDbContext db, TimeProvider clock)
{
    /// <summary>Reserves nothing: another customer can still use the coupon up before the order is placed.</summary>
    /// <param name="code">What the customer typed.</param>
    /// <param name="userId">Null for a guest, whose earlier orders nobody knows. Placing the order checks them.</param>
    /// <param name="items">Only what can be ordered.</param>
    /// <param name="cancellationToken">Stops the queries.</param>
    public async Task<AppliedCoupon> ApplyAsync(
        string code, Guid? userId, IReadOnlyList<CartItemResponse> items, CancellationToken cancellationToken)
    {
        var normalized = Coupon.Normalize(code);
        var coupon = await db.Coupons
            .AsNoTracking()
            .Include(coupon => coupon.Products)
            .Include(coupon => coupon.Categories)
            .AsSplitQuery()
            .SingleOrDefaultAsync(coupon => coupon.Code == normalized, cancellationToken);
        if (coupon is null)
        {
            return new AppliedCoupon(
                null, new CouponResult(CouponProblem.Inactive, 0, FreeShipping: false), [.. items.Select(_ => 0m)]);
        }

        var used = userId is null ? 0 : await CountUsesAsync(coupon.Id, userId.Value, cancellationToken);
        var described = await DescribeAsync(coupon, items, cancellationToken);
        var result = coupon.ApplyTo(described, used, clock.GetUtcNow());
        return new AppliedCoupon(coupon, result, coupon.Share(described, result.Discount));
    }

    /// <summary>
    /// Counts an order that was just added, or throws when others were faster. Needs a transaction: counting locks the
    /// coupon until its end, so everybody who wants the last use waits here.
    /// </summary>
    public async Task RedeemAsync(
        Coupon coupon, Guid userId, Guid orderId, decimal discount, CancellationToken cancellationToken)
    {
        var counted = await db.Coupons
            .Where(stored => stored.Id == coupon.Id
                && (stored.TotalUsageLimit == null || stored.UsedCount < stored.TotalUsageLimit))
            .ExecuteUpdateAsync(
                set => set.SetProperty(stored => stored.UsedCount, stored => stored.UsedCount + 1), cancellationToken);
        if (counted == 0)
        {
            throw CouponErrors.NotUsable(CouponProblem.UsedUp);
        }

        if (await CountUsesAsync(coupon.Id, userId, cancellationToken) >= coupon.PerCustomerUsageLimit)
        {
            throw CouponErrors.NotUsable(CouponProblem.CustomerLimitReached);
        }

        db.CouponUsages.Add(new CouponUsage
        {
            CouponId = coupon.Id,
            UserId = userId,
            OrderId = orderId,
            DiscountAmount = discount,
            UsedAt = clock.GetUtcNow()
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Counts an order again whose coupon was released, or throws when others used it up. The order keeps its price, so
    /// it doesn't matter whether the coupon is still valid, or exists.
    /// </summary>
    public async Task RedeemAgainAsync(
        string code, Guid userId, Guid orderId, decimal discount, CancellationToken cancellationToken)
    {
        var coupon = await db.Coupons.AsNoTracking()
            .SingleOrDefaultAsync(coupon => coupon.Code == code, cancellationToken);
        if (coupon is not null)
        {
            await RedeemAsync(coupon, userId, orderId, discount, cancellationToken);
        }
    }

    /// <summary>Lets the coupon of an order be used again. Does nothing without a coupon, or the second time.</summary>
    public async Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var couponId = await db.CouponUsages
            .Where(usage => usage.OrderId == orderId)
            .Select(usage => (Guid?)usage.CouponId)
            .SingleOrDefaultAsync(cancellationToken);
        if (couponId is null)
        {
            return;
        }

        // The coupon first, in the same order as RedeemAsync, so the two can't wait for each other.
        await db.Coupons
            .Where(coupon => coupon.Id == couponId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(coupon => coupon.UsedCount, coupon => coupon.UsedCount - 1), cancellationToken);
        await db.CouponUsages.Where(usage => usage.OrderId == orderId).ExecuteDeleteAsync(cancellationToken);
    }

    private Task<int> CountUsesAsync(Guid couponId, Guid userId, CancellationToken cancellationToken) =>
        db.CouponUsages.CountAsync(usage => usage.CouponId == couponId && usage.UserId == userId, cancellationToken);

    private async Task<List<CouponItem>> DescribeAsync(
        Coupon coupon, IReadOnlyList<CartItemResponse> items, CancellationToken cancellationToken)
    {
        Dictionary<Guid, List<Guid>> categoryIds = [];
        if (coupon.Categories.Count > 0)
        {
            var productIds = items.Select(item => item.Product.Id).Distinct().ToList();
            var own = await db.Products
                .Where(product => productIds.Contains(product.Id))
                .Select(product => new { product.Id, CategoryIds = product.Categories.Select(category => category.Id).ToList() })
                .ToListAsync(cancellationToken);
            var hierarchy = new CategoryHierarchy(await db.Categories
                .Select(category => new CategoryLink(category.Id, category.ParentId))
                .ToListAsync(cancellationToken));
            categoryIds = own.ToDictionary(
                product => product.Id,
                product => product.CategoryIds.SelectMany(hierarchy.WithAncestors).Distinct().ToList());
        }

        return
        [
            .. items.Select(item => new CouponItem(
                item.Product.Id, categoryIds.GetValueOrDefault(item.Product.Id) ?? [], item.LineTotal))
        ];
    }
}
