using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Wishlists;

/// <summary>Products that aren't in the store at the moment are left out, but come back together with the product.</summary>
public interface IWishlistService
{
    /// <summary>Returns the saved products, the last one saved first.</summary>
    Task<PagedResult<ProductSummary>> GetAllAsync(
        Guid userId, WishlistQuery query, CancellationToken cancellationToken);

    /// <summary>Returns the ids of all saved products, to mark them wherever they are shown.</summary>
    Task<IReadOnlyList<Guid>> GetProductIdsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Saves a product. Saving it again changes nothing.</summary>
    Task AddAsync(Guid userId, Guid productId, CancellationToken cancellationToken);

    /// <summary>Does nothing when the product isn't saved.</summary>
    Task RemoveAsync(Guid userId, Guid productId, CancellationToken cancellationToken);
}
