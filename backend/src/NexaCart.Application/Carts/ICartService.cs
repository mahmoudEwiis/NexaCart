namespace NexaCart.Application.Carts;

public interface ICartService
{
    /// <summary>Returns the cart with today's prices and stock, or an empty one.</summary>
    Task<CartResponse> GetAsync(CartOwner owner, CancellationToken cancellationToken);

    /// <summary>Adds a variant. A guest without a cart gets a new one, with a new token.</summary>
    Task<SavedCart> AddItemAsync(CartOwner owner, AddCartItemRequest request, CancellationToken cancellationToken);

    Task<SavedCart> UpdateItemAsync(
        CartOwner owner, Guid itemId, UpdateCartItemRequest request, CancellationToken cancellationToken);

    Task<SavedCart> RemoveItemAsync(CartOwner owner, Guid itemId, CancellationToken cancellationToken);

    /// <summary>Only keeps a coupon that works for the cart as it is. Otherwise the cart stays the same.</summary>
    Task<SavedCart> ApplyCouponAsync(
        CartOwner owner, ApplyCouponRequest request, CancellationToken cancellationToken);

    Task<SavedCart> RemoveCouponAsync(CartOwner owner, CancellationToken cancellationToken);

    Task ClearAsync(CartOwner owner, CancellationToken cancellationToken);

    /// <summary>
    /// Moves the items of the guest's cart to the customer's. Quantities are added up, but never to more than can be
    /// ordered. The guest's cart is gone afterwards, so repeating the call changes nothing.
    /// </summary>
    Task<CartMergeResponse> MergeAsync(Guid userId, string? guestToken, CancellationToken cancellationToken);

    /// <summary>
    /// Adds as much of these items to the customer's cart as can be ordered. What doesn't fit is in the response, and
    /// stops nothing.
    /// </summary>
    Task<CartMergeResponse> AddAllAsync(
        Guid userId, IReadOnlyCollection<AddCartItemRequest> items, CancellationToken cancellationToken);
}
