namespace NexaCart.Application.Catalog;

public interface IProductAttributeService
{
    /// <summary>Returns every attribute by name.</summary>
    Task<IReadOnlyList<ProductAttributeResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<ProductAttributeResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<ProductAttributeResponse> CreateAsync(ProductAttributeRequest request, CancellationToken cancellationToken);

    Task<ProductAttributeResponse> UpdateAsync(
        int id, ProductAttributeRequest request, CancellationToken cancellationToken);

    /// <summary>Only deletes an attribute that no variant uses.</summary>
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
