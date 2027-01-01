using NexaCart.Domain.Common;

namespace NexaCart.Domain.Carts;

/// <summary>What a customer or a guest wants to buy. It reserves nothing: that happens when the order is placed.</summary>
public sealed class Cart : IAuditable
{
    public Guid Id { get; private set; }

    /// <summary>Null for a guest. A customer has one cart at most.</summary>
    public Guid? UserId { get; init; }

    /// <summary>The hash of the secret in the guest's browser. Null for a customer.</summary>
    public string? GuestTokenHash { get; init; }

    /// <summary>When the cart of a guest can be deleted. Null for a customer, whose cart is kept.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>What the customer typed last. Whether it still works is decided again every time.</summary>
    public string? CouponCode { get; set; }

    public List<CartItem> Items { get; } = [];
}
