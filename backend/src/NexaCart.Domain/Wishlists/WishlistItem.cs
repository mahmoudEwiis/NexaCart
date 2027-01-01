namespace NexaCart.Domain.Wishlists;

/// <summary>A product that a customer saved for later. The items of a user are the wishlist.</summary>
public sealed class WishlistItem
{
    public required Guid UserId { get; init; }
    public required Guid ProductId { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}
