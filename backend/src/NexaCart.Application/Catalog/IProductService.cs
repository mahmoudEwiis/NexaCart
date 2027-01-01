using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Catalog;

/// <summary>Manages the products. Customers read them elsewhere.</summary>
public interface IProductService
{
    /// <summary>Returns the products that match the filters, the newest first.</summary>
    Task<PagedResult<AdminProductSummary>> GetAllAsync(AdminProductQuery query, CancellationToken cancellationToken);

    Task<AdminProductResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<AdminProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken);

    Task<AdminProductResponse> UpdateAsync(
        Guid id, UpdateProductRequest request, CancellationToken cancellationToken);

    Task<AdminProductResponse> SetStatusAsync(
        Guid id, ProductStatusRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
