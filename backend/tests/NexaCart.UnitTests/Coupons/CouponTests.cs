using System.Globalization;
using NexaCart.Domain.Coupons;

namespace NexaCart.UnitTests.Coupons;

public class CouponTests
{
    private static readonly Guid Shirt = Guid.NewGuid();
    private static readonly Guid Lamp = Guid.NewGuid();
    private static readonly Guid Clothes = Guid.NewGuid();
    private static readonly Guid Shirts = Guid.NewGuid();
    private static readonly Guid Home = Guid.NewGuid();

    private static readonly DateTimeOffset _now = new(2027, 1, 10, 12, 0, 0, TimeSpan.FromHours(2));

    [Fact]
    public void Code_is_always_normalized() =>
        Assert.Equal("EID-2027", new Coupon { Code = " Eid-2027 " }.Code);

    [Theory]
    [InlineData("200", "10", "20")]
    [InlineData("99.99", "15", "15")]
    // Exactly half a piaster goes up, not to the nearest even number.
    [InlineData("0.50", "25", "0.13")]
    [InlineData("4.50", "25", "1.13")]
    [InlineData("200", "100", "200")]
    public void Percentage_is_rounded_once(string total, string value, string discount) =>
        Assert.Equal(new CouponResult(null, Parse(discount), false), Apply(Percent(Parse(value)), Parse(total)));

    [Fact]
    public void Percentage_stops_at_its_maximum()
    {
        var coupon = Percent(10);
        coupon.MaximumDiscountAmount = 50;

        Assert.Equal(49.90m, Apply(coupon, 499).Discount);
        Assert.Equal(50, Apply(coupon, 501).Discount);
    }

    [Fact]
    public void Fixed_amount_is_never_more_than_the_products_cost()
    {
        Assert.Equal(50, Apply(Fixed(50), 200).Discount);
        Assert.Equal(30, Apply(Fixed(50), 30).Discount);
    }

    [Fact]
    public void Free_shipping_leaves_the_products_alone() => Assert.Equal(
        new CouponResult(null, 0, FreeShipping: true),
        Apply(new Coupon { Code = "SHIP", DiscountType = CouponDiscountType.FreeShipping }));

    [Fact]
    public void Works_from_its_start_until_just_before_its_end()
    {
        var coupon = Percent(10);
        coupon.StartsAt = _now;
        coupon.EndsAt = _now.AddTicks(1);
        Assert.Null(Apply(coupon).Problem);
        Assert.Equal(CouponState.Active, coupon.StateAt(_now));

        coupon.EndsAt = _now;
        Assert.Equal(CouponProblem.Expired, Apply(coupon).Problem);
        Assert.Equal(CouponState.Expired, coupon.StateAt(_now));

        (coupon.StartsAt, coupon.EndsAt) = (_now.AddTicks(1), null);
        Assert.Equal(CouponProblem.NotStarted, Apply(coupon).Problem);
        Assert.Equal(CouponState.Scheduled, coupon.StateAt(_now));
    }

    [Fact]
    public void Turned_off_coupon_does_nothing()
    {
        var coupon = Percent(10);
        coupon.IsActive = false;

        Assert.Equal(new CouponResult(CouponProblem.Inactive, 0, false), Apply(coupon));
        Assert.Equal(CouponState.Inactive, coupon.StateAt(_now));
    }

    [Theory]
    [InlineData(2, null)]
    [InlineData(3, CouponProblem.UsedUp)]
    // Employees can lower the limit afterwards.
    [InlineData(4, CouponProblem.UsedUp)]
    public void Total_limit_counts_every_customer(int used, CouponProblem? problem)
    {
        var coupon = new Coupon
        {
            Code = "SAVE",
            DiscountType = CouponDiscountType.FixedAmount,
            DiscountValue = 10,
            TotalUsageLimit = 3,
            UsedCount = used
        };

        Assert.Equal(problem, Apply(coupon).Problem);
        Assert.Equal(problem is null ? CouponState.Active : CouponState.UsedUp, coupon.StateAt(_now));
    }

    [Fact]
    public void Customer_limit_counts_one_customer()
    {
        var coupon = Percent(10);
        Assert.Null(Apply(coupon, used: 99).Problem);

        coupon.PerCustomerUsageLimit = 2;
        Assert.Null(Apply(coupon, used: 1).Problem);
        Assert.Equal(CouponProblem.CustomerLimitReached, Apply(coupon, used: 2).Problem);
    }

    [Fact]
    public void Minimum_can_be_reached_exactly()
    {
        var coupon = Percent(10);
        coupon.MinimumOrderAmount = 200;

        Assert.Null(Apply(coupon, 200).Problem);
        Assert.Equal(new CouponResult(CouponProblem.MinimumNotReached, 0, false), Apply(coupon, 199.99m));
    }

    [Fact]
    public void Restricted_coupon_only_reduces_what_it_is_for()
    {
        var byProduct = Percent(10);
        byProduct.Products.Add(new CouponProduct { ProductId = Lamp });
        Assert.Equal(30, byProduct.ApplyTo(Items(100, 300), 0, _now).Discount);

        var byParentCategory = Fixed(150);
        byParentCategory.Categories.Add(new CouponCategory { CategoryId = Clothes });
        Assert.Equal(100, byParentCategory.ApplyTo(Items(100, 300), 0, _now).Discount);

        // Either is enough, and nothing counts twice.
        byParentCategory.Products.Add(new CouponProduct { ProductId = Shirt });
        Assert.Equal(100, byParentCategory.ApplyTo(Items(100, 300), 0, _now).Discount);
    }

    [Fact]
    public void Minimum_counts_every_product_of_a_restricted_coupon()
    {
        var coupon = Percent(10);
        coupon.MinimumOrderAmount = 400;
        coupon.Products.Add(new CouponProduct { ProductId = Shirt });

        Assert.Equal(10, coupon.ApplyTo(Items(100, 300), 0, _now).Discount);
    }

    [Theory]
    [InlineData(CouponDiscountType.Percentage)]
    [InlineData(CouponDiscountType.FixedAmount)]
    [InlineData(CouponDiscountType.FreeShipping)]
    public void Restricted_coupon_needs_a_matching_product(CouponDiscountType type)
    {
        var coupon = new Coupon { Code = "SAVE", DiscountType = type, DiscountValue = 10 };
        coupon.Categories.Add(new CouponCategory { CategoryId = Home });

        Assert.Equal(new CouponResult(CouponProblem.NoMatchingItems, 0, false), Apply(coupon));
    }

    [Theory]
    [InlineData("50", "100 100 100", "16.67 16.66 16.67")]
    [InlineData("0.01", "100 100 100", "0 0.01 0")]
    [InlineData("0.05", "0.01 0.01 0.01 0.01 0.02", "0.01 0.01 0.01 0 0.02")]
    [InlineData("300", "100 200", "100 200")]
    [InlineData("0", "100 200", "0 0")]
    public void Shares_add_up_to_the_discount(string discount, string totals, string shares)
    {
        var items = totals.Split(' ').Select(total => new CouponItem(Shirt, [], Parse(total))).ToList();

        var result = Fixed(1).Share(items, Parse(discount));

        Assert.Equal(shares.Split(' ').Select(Parse), result);
        Assert.Equal(Parse(discount), result.Sum());
    }

    [Fact]
    public void Only_matching_items_share_the_discount()
    {
        var coupon = Fixed(30);
        coupon.Products.Add(new CouponProduct { ProductId = Lamp });

        Assert.Equal([0, 30], coupon.Share(Items(100, 300), 30));
    }

    private static Coupon Percent(decimal value) =>
        new() { Code = "SAVE", DiscountType = CouponDiscountType.Percentage, DiscountValue = value };

    private static Coupon Fixed(decimal value) =>
        new() { Code = "SAVE", DiscountType = CouponDiscountType.FixedAmount, DiscountValue = value };

    private static CouponItem[] Items(decimal shirts, decimal lamps) =>
        [new(Shirt, [Clothes, Shirts], shirts), new(Lamp, [Home], lamps)];

    private static CouponResult Apply(Coupon coupon, decimal total = 200, int used = 0) =>
        coupon.ApplyTo([new(Shirt, [Clothes, Shirts], total)], used, _now);

    // Attributes can't hold decimals.
    private static decimal Parse(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);
}
