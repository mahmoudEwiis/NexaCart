using NexaCart.Application.Images;

namespace NexaCart.Application.Catalog;

public interface IBrandService
{
    /// <summary>Returns the active brands by name.</summary>
    Task<IReadOnlyList<BrandResponse>> GetActiveAsync(CancellationToken cancellationToken);

    /// <summary>Returns every brand by name.</summary>
    Task<IReadOnlyList<AdminBrandResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<AdminBrandResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<AdminBrandResponse> CreateAsync(BrandRequest request, CancellationToken cancellationToken);

    Task<AdminBrandResponse> UpdateAsync(Guid id, BrandRequest request, CancellationToken cancellationToken);

    /// <summary>Replaces the logo, if there is one.</summary>
    Task<AdminBrandResponse> SetLogoAsync(Guid id, ImageUpload upload, CancellationToken cancellationToken);

    Task<AdminBrandResponse> RemoveLogoAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Only deletes a brand without products.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
