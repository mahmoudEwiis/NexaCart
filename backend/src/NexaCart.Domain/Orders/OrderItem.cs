namespace NexaCart.Domain.Orders;

/// <summary>
/// A variant in an order. It keeps what the customer saw, so the order stays readable when the product changes.
/// </summary>
public sealed class OrderItem
{
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }

    /// <summary>Its place in the order, which is the one it had in the cart.</summary>
    public int Position { get; internal set; }

    /// <summary>Only leads to the product of today. A variant that was ordered can't be deleted.</summary>
    public required Guid ProductVariantId { get; init; }

    public required string Sku { get; init; }
    public required string ProductName { get; init; }
    public string? ProductNameAr { get; init; }

    /// <summary>Such as "Color: Black, Size: M". Null when the product has no choices.</summary>
    public string? VariantDescription { get; init; }

    public string? VariantDescriptionAr { get; init; }

    /// <summary>In Egyptian pounds, tax included.</summary>
    public required decimal UnitPrice { get; init; }

    public required int Quantity { get; init; }

    /// <summary>The part of the coupon's discount that belongs to all of these pieces together.</summary>
    public decimal DiscountAmount { get; init; }

    /// <summary>Without the discount.</summary>
    public decimal LineTotal => UnitPrice * Quantity;

    /// <summary>What the customer paid for some of the pieces, with their part of the discount taken off.</summary>
    public decimal PaidFor(int quantity) => decimal.Round(
        (LineTotal - DiscountAmount) * quantity / Quantity, 2, MidpointRounding.AwayFromZero);
}
