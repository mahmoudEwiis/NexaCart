using NexaCart.Domain.Common;

namespace NexaCart.Domain.Carts;

/// <summary>A variant in a cart, once. It has no price, because customers pay the price of the moment they order.</summary>
public sealed class CartItem : IAuditable
{
    public Guid Id { get; private set; }
    public Guid CartId { get; private set; }
    public Guid ProductVariantId { get; init; }
    public int Quantity { get; set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
}
