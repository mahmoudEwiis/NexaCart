using NexaCart.Domain.Common;

namespace NexaCart.Domain.Coupons;

/// <summary>A code that makes an order cheaper. An order has at most one.</summary>
public sealed class Coupon : IAuditable
{
    public Guid Id { get; private set; }

    /// <summary>What customers type. Always normalized, so that no two coupons differ only in their case.</summary>
    public required string Code
    {
        get;
        set => field = Normalize(value);
    }

    public CouponDiscountType DiscountType { get; set; }

    /// <summary>In percent or in pounds. Null for free shipping.</summary>
    public decimal? DiscountValue { get; set; }

    /// <summary>What all the products have to cost together, without the delivery. Null without a minimum.</summary>
    public decimal? MinimumOrderAmount { get; set; }

    /// <summary>The most that a percentage can take off. Null without a limit.</summary>
    public decimal? MaximumDiscountAmount { get; set; }

    /// <summary>The first moment it works. Null when it works right away.</summary>
    public DateTimeOffset? StartsAt { get; set; }

    /// <summary>The first moment it no longer works. Null when it never ends.</summary>
    public DateTimeOffset? EndsAt { get; set; }

    /// <summary>For all customers together. Null without a limit.</summary>
    public int? TotalUsageLimit { get; set; }

    /// <summary>Null without a limit.</summary>
    public int? PerCustomerUsageLimit { get; set; }

    /// <summary>The number of orders that have it.</summary>
    public int UsedCount { get; init; }

    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>What it is limited to, together with the categories. For every product when both are empty.</summary>
    public List<CouponProduct> Products { get; } = [];

    /// <summary>Also stand for everything below them.</summary>
    public List<CouponCategory> Categories { get; } = [];

    public static string Normalize(string code) => code.Trim().ToUpperInvariant();

    public CouponState StateAt(DateTimeOffset now) => this switch
    {
        { IsActive: false } => CouponState.Inactive,
        _ when now >= EndsAt => CouponState.Expired,
        _ when UsedCount >= TotalUsageLimit => CouponState.UsedUp,
        _ when now < StartsAt => CouponState.Scheduled,
        _ => CouponState.Active
    };

    /// <summary>Decides whether these items can have the coupon, and what it takes off.</summary>
    /// <param name="items">Everything in the order, including what the coupon isn't for.</param>
    /// <param name="usedByCustomer">How many orders of this customer have it already.</param>
    /// <param name="now">When the order is placed.</param>
    public CouponResult ApplyTo(IReadOnlyCollection<CouponItem> items, int usedByCustomer, DateTimeOffset now)
    {
        var matching = items.Where(IsFor).ToList();
        if (FindProblem(items, matching, usedByCustomer, now) is { } problem)
        {
            return new CouponResult(problem, 0, FreeShipping: false);
        }

        var total = matching.Sum(item => item.Total);
        return DiscountType switch
        {
            CouponDiscountType.Percentage => new CouponResult(null, PercentageOf(total), FreeShipping: false),
            CouponDiscountType.FixedAmount => new CouponResult(
                null, Math.Min(DiscountValue.GetValueOrDefault(), total), FreeShipping: false),
            CouponDiscountType.FreeShipping => new CouponResult(null, 0, FreeShipping: true),
            _ => throw new InvalidOperationException($"Unknown discount type {DiscountType}.")
        };
    }

    /// <summary>
    /// Splits a discount over the items it is for, by what they cost. The parts add up to exactly the discount, and none
    /// is more than its item costs, so a returned item is worth what was really paid for it.
    /// </summary>
    /// <returns>One amount for each item, in the same order.</returns>
    public IReadOnlyList<decimal> Share(IReadOnlyList<CouponItem> items, decimal discount)
    {
        var total = items.Where(IsFor).Sum(item => item.Total);
        var (cost, shared) = (0m, 0m);
        List<decimal> shares = [];
        foreach (var item in items)
        {
            if (discount == 0 || !IsFor(item))
            {
                shares.Add(0);
                continue;
            }

            // Rounds the sum so far instead of the part, so the differences never pile up.
            cost += item.Total;
            var sharedSoFar = decimal.Round(discount * cost / total, 2, MidpointRounding.AwayFromZero);
            shares.Add(sharedSoFar - shared);
            shared = sharedSoFar;
        }

        return shares;
    }

    private CouponProblem? FindProblem(
        IReadOnlyCollection<CouponItem> items,
        List<CouponItem> matching,
        int usedByCustomer,
        DateTimeOffset now) => StateAt(now) switch
        {
            CouponState.Inactive => CouponProblem.Inactive,
            CouponState.Scheduled => CouponProblem.NotStarted,
            CouponState.Expired => CouponProblem.Expired,
            CouponState.UsedUp => CouponProblem.UsedUp,
            _ when usedByCustomer >= PerCustomerUsageLimit => CouponProblem.CustomerLimitReached,
            _ when matching.Count == 0 => CouponProblem.NoMatchingItems,
            _ when items.Sum(item => item.Total) < MinimumOrderAmount => CouponProblem.MinimumNotReached,
            _ => null
        };

    private bool IsFor(CouponItem item) =>
        (Products.Count == 0 && Categories.Count == 0)
        || Products.Exists(product => product.ProductId == item.ProductId)
        || Categories.Exists(category => item.CategoryIds.Contains(category.CategoryId));

    /// <summary>Rounded once for the whole order, like the tax.</summary>
    private decimal PercentageOf(decimal total)
    {
        var discount = decimal.Round(
            total * DiscountValue.GetValueOrDefault() / 100, 2, MidpointRounding.AwayFromZero);
        return Math.Min(discount, MaximumDiscountAmount ?? discount);
    }
}
