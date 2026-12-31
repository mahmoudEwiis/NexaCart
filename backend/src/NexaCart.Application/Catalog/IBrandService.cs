namespace NexaCart.Application.Catalog;

public interface IBrandService
{
    /// <summary>Returns the active brands by name.</summary>
    Task<IReadOnlyList<BrandResponse>> GetActiveAsync(CancellationToken cancellationToken);

    /// <summary>Returns every brand by name.</summary>
    Task<IReadOnlyList<AdminBrandResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<AdminBrandResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<AdminBrandResponse> CreateAsync(BrandRequest request, CancellationToken cancellationToken);

    Task<AdminBrandResponse> UpdateAsync(int id, BrandRequest request, CancellationToken cancellationToken);

    /// <summary>Only deletes a brand without products.</summary>
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
