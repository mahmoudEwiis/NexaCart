using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Carts;

public static class CartErrors
{
    public static NotFoundException ItemNotFound() => new("cart_item_not_found", "The item is not in the cart");

    /// <summary>Doesn't tell whether it ever existed.</summary>
    public static BusinessRuleException VariantUnavailable() =>
        new("variant_unavailable", "This is not for sale");

    public static BusinessRuleException Empty() => new("cart_empty", "The cart is empty");

    public static BusinessRuleException QuantityLimit() => new(
        "cart_quantity_limit", $"A cart can have up to {CartRules.MaxQuantity} of the same item");

    public static BusinessRuleException Full() =>
        new("cart_full", $"A cart can have up to {CartRules.MaxItems} different items");
}
