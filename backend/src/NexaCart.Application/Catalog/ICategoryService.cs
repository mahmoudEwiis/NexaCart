using NexaCart.Application.Images;

namespace NexaCart.Application.Catalog;

public interface ICategoryService
{
    /// <summary>Returns the top-level categories with everything below them, without the inactive ones.</summary>
    Task<IReadOnlyList<CategoryResponse>> GetTreeAsync(CancellationToken cancellationToken);

    /// <summary>Returns every category in one list, in display order.</summary>
    Task<IReadOnlyList<AdminCategoryResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<AdminCategoryResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<AdminCategoryResponse> CreateAsync(CategoryRequest request, CancellationToken cancellationToken);

    Task<AdminCategoryResponse> UpdateAsync(Guid id, CategoryRequest request, CancellationToken cancellationToken);

    /// <summary>Replaces the image, if there is one.</summary>
    Task<AdminCategoryResponse> SetImageAsync(Guid id, ImageUpload upload, CancellationToken cancellationToken);

    Task<AdminCategoryResponse> RemoveImageAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Only deletes a category without subcategories or products.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
