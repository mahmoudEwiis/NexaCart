using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Catalog;

/// <summary>What customers see: only published, active products, without hidden variants, brands and categories.</summary>
public interface IStoreProductService
{
    Task<PagedResult<ProductSummary>> GetAllAsync(ProductQuery query, CancellationToken cancellationToken);

    Task<ProductDetails> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<ProductDetails> GetBySlugAsync(string slug, CancellationToken cancellationToken);

    /// <summary>Returns a few other products, those that share the most categories first.</summary>
    Task<IReadOnlyList<ProductSummary>> GetRelatedAsync(Guid id, CancellationToken cancellationToken);
}
