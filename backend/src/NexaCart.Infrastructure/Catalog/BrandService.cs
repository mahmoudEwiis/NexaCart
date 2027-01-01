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

internal sealed class BrandService(ApplicationDbContext db, IAuditLog audit, ImageStore images) : IBrandService
{
    public async Task<IReadOnlyList<BrandResponse>> GetActiveAsync(CancellationToken cancellationToken)
    {
        var baseUrl = images.BaseUrl;
        return await db.Brands
            .Where(brand => brand.IsActive)
            .OrderBy(brand => brand.Name)
            .Select(brand => new BrandResponse(
                brand.Id,
                brand.Name,
                brand.NameAr,
                brand.Slug,
                brand.Description,
                brand.DescriptionAr,
                ImageResponse.From(baseUrl, brand.LogoKey)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminBrandResponse>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.Brands.OrderBy(brand => brand.Name).Select(ToResponse(images.BaseUrl)).ToListAsync(cancellationToken);

    public async Task<AdminBrandResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Brands.Where(brand => brand.Id == id).Select(ToResponse(images.BaseUrl)).SingleOrDefaultAsync(cancellationToken)
            ?? throw CatalogErrors.BrandNotFound();

    public async Task<AdminBrandResponse> CreateAsync(BrandRequest request, CancellationToken cancellationToken)
    {
        await EnsureNameIsFreeAsync(null, request, cancellationToken);
        var brand = new Brand
        {
            Name = request.Name.Trim(),
            Slug = await SlugPicker.PickAsync(db.Brands.Select(other => other.Slug), request, cancellationToken)
        };
        Apply(request, brand);
        db.Brands.Add(brand);
        await SaveAsync(cancellationToken);
        return await GetAsync(brand.Id, cancellationToken);
    }

    public async Task<AdminBrandResponse> UpdateAsync(
        Guid id, BrandRequest request, CancellationToken cancellationToken)
    {
        var brand = await FindAsync(id, cancellationToken);
        await EnsureNameIsFreeAsync(id, request, cancellationToken);
        if (!string.IsNullOrEmpty(request.Slug))
        {
            brand.Slug = await SlugPicker.PickAsync(
                db.Brands.Where(other => other.Id != id).Select(other => other.Slug), request, cancellationToken);
        }

        Apply(request, brand);
        await SaveAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<AdminBrandResponse> SetLogoAsync(
        Guid id, ImageUpload upload, CancellationToken cancellationToken)
    {
        var brand = await FindAsync(id, cancellationToken);
        var oldKey = brand.LogoKey;
        await images.AddAsync("brands", upload, key =>
        {
            brand.LogoKey = key;
            return db.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
        await images.RemoveAsync(oldKey);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<AdminBrandResponse> RemoveLogoAsync(Guid id, CancellationToken cancellationToken)
    {
        var brand = await FindAsync(id, cancellationToken);
        var oldKey = brand.LogoKey;
        brand.LogoKey = null;
        await db.SaveChangesAsync(cancellationToken);
        await images.RemoveAsync(oldKey);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var brand = await FindAsync(id, cancellationToken);
        db.Brands.Remove(brand);
        audit.Record(AuditActions.BrandDeleted, "Brand", id, new { brand.Name, brand.Slug });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            throw CatalogErrors.BrandHasProducts(exception);
        }

        await images.RemoveAsync(brand.LogoKey);
    }

    private static Expression<Func<Brand, AdminBrandResponse>> ToResponse(string baseUrl) =>
        brand => new AdminBrandResponse(
            brand.Id,
            brand.Name,
            brand.NameAr,
            brand.Slug,
            brand.Description,
            brand.DescriptionAr,
            ImageResponse.From(baseUrl, brand.LogoKey),
            brand.IsActive,
            brand.CreatedAt,
            brand.UpdatedAt);

    private static void Apply(BrandRequest request, Brand brand)
    {
        brand.Name = request.Name.Trim();
        brand.NameAr = request.NameAr.TrimToNull();
        brand.Description = request.Description.TrimToNull();
        brand.DescriptionAr = request.DescriptionAr.TrimToNull();
        brand.IsActive = request.IsActive;
    }

    private async Task<Brand> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Brands.SingleOrDefaultAsync(brand => brand.Id == id, cancellationToken)
            ?? throw CatalogErrors.BrandNotFound();

    private async Task EnsureNameIsFreeAsync(Guid? id, BrandRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await db.Brands.AnyAsync(other => other.Name == name && other.Id != id, cancellationToken))
        {
            throw CatalogErrors.BrandNameTaken();
        }
    }

    /// <summary>Another request can take the name or slug after they were checked.</summary>
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateIn(BrandConfiguration.NameIndex))
        {
            throw CatalogErrors.BrandNameTaken(exception);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateIn(BrandConfiguration.SlugIndex))
        {
            throw CatalogErrors.SlugTaken(exception);
        }
    }
}
