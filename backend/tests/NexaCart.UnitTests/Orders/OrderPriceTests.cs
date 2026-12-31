using NexaCart.Domain.Orders;

namespace NexaCart.UnitTests.Orders;

public class OrderPriceTests
{
    [Fact]
    public void Total_is_the_products_and_the_delivery_with_the_tax_inside()
    {
        var price = OrderPrice.Calculate([new(250, 2), new(79.99m, 3)], 60, freeShippingThreshold: null, taxRate: 14);

        Assert.Equal(739.97m, price.Subtotal);
        Assert.Equal(60, price.ShippingFee);
        Assert.Equal(799.97m, price.GrandTotal);
        Assert.Equal(98.24m, price.TaxTotal);
    }

    [Theory]
    [InlineData("114", "14", "14")]
    [InlineData("100", "0", "0")]
    [InlineData("100", "100", "50")]
    // Exactly half a piaster goes up, not to the nearest even number.
    [InlineData("0.09", "20", "0.02")]
    [InlineData("0.27", "20", "0.05")]
    public void Tax_is_the_part_of_the_total_that_the_rate_added(string total, string rate, string tax) =>
        Assert.Equal(Parse(tax), OrderPrice.Calculate([new(Parse(total), 1)], 0, null, Parse(rate)).TaxTotal);

    [Theory]
    [InlineData("999.99", "60")]
    [InlineData("1000", "0")]
    [InlineData("1000.01", "0")]
    public void Delivery_is_free_from_the_threshold_on(string subtotal, string fee)
    {
        var price = OrderPrice.Calculate([new(Parse(subtotal), 1)], 60, freeShippingThreshold: 1000, taxRate: 14);

        Assert.Equal(Parse(fee), price.ShippingFee);
        Assert.Equal(Parse(subtotal) + Parse(fee), price.GrandTotal);
    }

    [Fact]
    public void Delivery_does_not_count_towards_the_threshold() =>
        Assert.Equal(60, OrderPrice.Calculate([new(950, 1)], 60, freeShippingThreshold: 1000, taxRate: 14).ShippingFee);

    [Fact]
    public void Discount_comes_off_the_products_and_lowers_the_tax()
    {
        var price = OrderPrice.Calculate([new(100, 2)], 60, freeShippingThreshold: null, taxRate: 14, discount: 50);

        Assert.Equal(new OrderPrice(200, 50, 60, 25.79m, 210), price);
    }

    [Fact]
    public void Only_free_shipping_changes_the_delivery()
    {
        // The products reached the threshold, whatever the coupon takes off.
        Assert.Equal(0, OrderPrice.Calculate([new(1000, 1)], 60, 1000, 14, discount: 500).ShippingFee);
        Assert.Equal(60, OrderPrice.Calculate([new(100, 1)], 60, 1000, 14, discount: 100).GrandTotal);
        Assert.Equal(100, OrderPrice.Calculate([new(100, 1)], 60, 1000, 14, freeShipping: true).GrandTotal);
    }

    [Fact]
    public void Largest_order_does_not_lose_a_piaster()
    {
        var lines = Enumerable.Repeat(new OrderLine(9_999_999.99m, 10), 50).ToList();

        Assert.Equal(4_999_999_995m, OrderPrice.Calculate(lines, 0, null, 14).GrandTotal);
    }

    [Fact]
    public void Impossible_values_are_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderPrice.Calculate([], 60, null, 14));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderPrice.Calculate([new(0, 1)], 60, null, 14));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderPrice.Calculate([new(100, 0)], 60, null, 14));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderPrice.Calculate([new(100, 1)], -1, null, 14));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderPrice.Calculate([new(100, 1)], 60, null, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderPrice.Calculate([new(100, 1)], 60, null, 14, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => OrderPrice.Calculate([new(100, 1)], 60, null, 14, 100.01m));
    }

    // Attributes can't hold decimals.
    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
