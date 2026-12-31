namespace NexaCart.Application.Catalog;

public interface ICategoryService
{
    /// <summary>Returns the top-level categories with everything below them, without the inactive ones.</summary>
    Task<IReadOnlyList<CategoryResponse>> GetTreeAsync(CancellationToken cancellationToken);

    /// <summary>Returns every category in one list, in display order.</summary>
    Task<IReadOnlyList<AdminCategoryResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<AdminCategoryResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<AdminCategoryResponse> CreateAsync(CategoryRequest request, CancellationToken cancellationToken);

    Task<AdminCategoryResponse> UpdateAsync(int id, CategoryRequest request, CancellationToken cancellationToken);

    /// <summary>Only deletes a category without subcategories or products.</summary>
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
