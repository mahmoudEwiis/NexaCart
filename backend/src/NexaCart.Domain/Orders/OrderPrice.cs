namespace NexaCart.Domain.Orders;

/// <summary>Some pieces of one variant, at the price of the moment the order is placed.</summary>
public readonly record struct OrderLine(decimal UnitPrice, int Quantity)
{
    public decimal Total => UnitPrice * Quantity;
}

/// <summary>What a customer pays, in Egyptian pounds.</summary>
/// <param name="Subtotal">All the products.</param>
/// <param name="ShippingFee">Zero when the delivery is free.</param>
/// <param name="TaxTotal">How much of the grand total is tax. It is already in the prices, so it is never added.</param>
/// <param name="GrandTotal">The products and the delivery.</param>
public sealed record OrderPrice(decimal Subtotal, decimal ShippingFee, decimal TaxTotal, decimal GrandTotal)
{
    /// <param name="lines">At least one.</param>
    /// <param name="shippingPrice">Of the governorate that the order goes to.</param>
    /// <param name="freeShippingThreshold">Products for at least this much are delivered for free. Null without such an offer.</param>
    /// <param name="taxRate">In percent.</param>
    public static OrderPrice Calculate(
        IReadOnlyCollection<OrderLine> lines, decimal shippingPrice, decimal? freeShippingThreshold, decimal taxRate)
    {
        ArgumentOutOfRangeException.ThrowIfZero(lines.Count, nameof(lines));
        ArgumentOutOfRangeException.ThrowIfNegative(shippingPrice);
        ArgumentOutOfRangeException.ThrowIfNegative(taxRate);
        foreach (var line in lines)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(line.UnitPrice, nameof(lines));
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(line.Quantity, nameof(lines));
        }

        var subtotal = lines.Sum(line => line.Total);
        var shippingFee = subtotal >= freeShippingThreshold ? 0 : shippingPrice;
        var grandTotal = subtotal + shippingFee;

        return new OrderPrice(subtotal, shippingFee, TaxIn(grandTotal, taxRate), grandTotal);
    }

    /// <summary>
    /// With 14%, 114 pounds are 100 and a tax of 14. Rounded once, for the whole order, so the lines of an invoice
    /// can't add up to something else.
    /// </summary>
    private static decimal TaxIn(decimal amount, decimal taxRate) =>
        decimal.Round(amount * taxRate / (100 + taxRate), 2, MidpointRounding.AwayFromZero);
}
