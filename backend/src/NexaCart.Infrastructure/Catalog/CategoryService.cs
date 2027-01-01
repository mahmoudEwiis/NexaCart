using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Catalog;
using NexaCart.Application.Images;
using NexaCart.Domain.Catalog;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Configurations;

namespace NexaCart.Infrastructure.Catalog;

internal sealed class CategoryService(ApplicationDbContext db, IAuditLog audit, ImageStore images) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryResponse>> GetTreeAsync(CancellationToken cancellationToken)
    {
        var categories = await InDisplayOrder().Where(category => category.IsActive).ToListAsync(cancellationToken);
        var byParent = categories.ToLookup(category => category.ParentId);
        return Below(null);

        // Never reaches the categories below an inactive one.
        List<CategoryResponse> Below(Guid? parentId) =>
        [
            .. byParent[parentId].Select(category => new CategoryResponse(
                category.Id,
                category.Name,
                category.NameAr,
                category.Slug,
                category.Description,
                category.DescriptionAr,
                ImageResponse.From(images.BaseUrl, category.ImageKey),
                Below(category.Id)))
        ];
    }

    public async Task<IReadOnlyList<AdminCategoryResponse>> GetAllAsync(CancellationToken cancellationToken) =>
        await InDisplayOrder().Select(ToResponse(images.BaseUrl)).ToListAsync(cancellationToken);

    public async Task<AdminCategoryResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Categories.Where(category => category.Id == id).Select(ToResponse(images.BaseUrl))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw CatalogErrors.CategoryNotFound();

    public async Task<AdminCategoryResponse> CreateAsync(
        CategoryRequest request, CancellationToken cancellationToken)
    {
        var id = await ChangeAsync(async ct =>
        {
            await EnsureCanPlaceAsync(null, request.ParentId, ct);
            var category = new Category
            {
                Name = request.Name.Trim(),
                Slug = await SlugPicker.PickAsync(db.Categories.Select(other => other.Slug), request, ct)
            };
            Apply(request, category);
            db.Categories.Add(category);
            await db.SaveChangesAsync(ct);
            return category.Id;
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task<AdminCategoryResponse> UpdateAsync(
        Guid id, CategoryRequest request, CancellationToken cancellationToken)
    {
        await ChangeAsync(async ct =>
        {
            var category = await FindAsync(id, ct);
            await EnsureCanPlaceAsync(id, request.ParentId, ct);
            if (!string.IsNullOrEmpty(request.Slug))
            {
                category.Slug = await SlugPicker.PickAsync(
                    db.Categories.Where(other => other.Id != id).Select(other => other.Slug), request, ct);
            }

            Apply(request, category);
            return await db.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task<AdminCategoryResponse> SetImageAsync(
        Guid id, ImageUpload upload, CancellationToken cancellationToken)
    {
        var category = await FindAsync(id, cancellationToken);
        var oldKey = category.ImageKey;
        await images.AddAsync("categories", upload, key =>
        {
            category.ImageKey = key;
            return db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
        await images.RemoveAsync(oldKey);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<AdminCategoryResponse> RemoveImageAsync(Guid id, CancellationToken cancellationToken)
    {
        var category = await FindAsync(id, cancellationToken);
        var oldKey = category.ImageKey;
        category.ImageKey = null;
        await db.SaveChangesAsync(cancellationToken);
        await images.RemoveAsync(oldKey);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        string? imageKey = null;
        await ChangeAsync(async ct =>
        {
            var category = await FindAsync(id, ct);
            if (await db.Categories.AnyAsync(child => child.ParentId == id, ct))
            {
                throw CatalogErrors.CategoryHasChildren();
            }

            if (await db.Products.AnyAsync(product => product.Categories.Any(own => own.Id == id), ct))
            {
                throw CatalogErrors.CategoryHasProducts();
            }

            if (await db.CouponCategories.AnyAsync(link => link.CategoryId == id, ct))
            {
                throw CatalogErrors.CategoryHasCoupons();
            }

            imageKey = category.ImageKey;
            db.Categories.Remove(category);
            audit.Record(AuditActions.CategoryDeleted, "Category", id, new { category.Name, category.Slug });
            return await db.SaveChangesAsync(ct);
        }, cancellationToken);
        await images.RemoveAsync(imageKey);
    }

    private static Expression<Func<Category, AdminCategoryResponse>> ToResponse(string baseUrl) =>
        category => new AdminCategoryResponse(
            category.Id,
            category.Name,
            category.NameAr,
            category.Slug,
            category.Description,
            category.DescriptionAr,
            ImageResponse.From(baseUrl, category.ImageKey),
            category.ParentId,
            category.DisplayOrder,
            category.IsActive,
            category.CreatedAt,
            category.UpdatedAt);

    private static void Apply(CategoryRequest request, Category category)
    {
        category.ParentId = request.ParentId;
        category.Name = request.Name.Trim();
        category.NameAr = request.NameAr.TrimToNull();
        category.Description = request.Description.TrimToNull();
        category.DescriptionAr = request.DescriptionAr.TrimToNull();
        category.DisplayOrder = request.DisplayOrder;
        category.IsActive = request.IsActive;
    }

    private IOrderedQueryable<Category> InDisplayOrder() => db.Categories.AsNoTracking()
        .OrderBy(category => category.DisplayOrder)
        .ThenBy(category => category.Name)
        .ThenBy(category => category.Id);

    private async Task<Category> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Categories.SingleOrDefaultAsync(category => category.Id == id, cancellationToken)
            ?? throw CatalogErrors.CategoryNotFound();

    private async Task EnsureCanPlaceAsync(Guid? id, Guid? parentId, CancellationToken cancellationToken)
    {
        var links = await db.Categories
            .Select(category => new CategoryLink(category.Id, category.ParentId))
            .ToListAsync(cancellationToken);
        new CategoryHierarchy(links).EnsureCanPlace(id, parentId);
    }

    /// <summary>
    /// Runs the changes to the tree one after the other. Otherwise moving A below B and B below A at the same moment
    /// would both be allowed, and leave a circle.
    /// </summary>
    private async Task<T> ChangeAsync<T>(
        Func<CancellationToken, Task<T>> change, CancellationToken cancellationToken)
    {
        try
        {
            return await db.InTransactionAsync(async ct =>
            {
                await db.Database.ExecuteSqlAsync(
                    $"""
                    DECLARE @result int;
                    EXEC @result = sp_getapplock @Resource = 'CategoryTree', @LockMode = 'Exclusive', @LockTimeout = 10000;
                    IF @result < 0 THROW 50000, 'The category tree is locked.', 1;
                    """,
                    ct);
                return await change(ct);
            }, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateIn(CategoryConfiguration.SlugIndex))
        {
            throw CatalogErrors.SlugTaken(exception);
        }
        catch (DbUpdateException exception) when (exception.IsViolationOf(CouponCategoryConfiguration.CategoryKey))
        {
            throw CatalogErrors.CategoryHasCoupons(exception);
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            // Products don't wait for the lock. One was added to the category after it was checked.
            throw CatalogErrors.CategoryHasProducts(exception);
        }
    }
}
