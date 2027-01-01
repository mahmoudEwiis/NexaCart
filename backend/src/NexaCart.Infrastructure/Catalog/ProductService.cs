using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Application.Inventory;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Inventory;
using NexaCart.Domain.Reviews;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Configurations;

namespace NexaCart.Infrastructure.Catalog;

internal sealed class ProductService(ApplicationDbContext db, IAuditLog audit, ImageStore images) : IProductService
{
    public async Task<PagedResult<AdminProductSummary>> GetAllAsync(
        AdminProductQuery query, CancellationToken cancellationToken)
    {
        var products = await FilterAsync(query, cancellationToken);
        var baseUrl = images.BaseUrl;
        var totalCount = await products.CountAsync(cancellationToken);
        var page = await products
            .OrderByDescending(product => product.CreatedAt)
            .ThenByDescending(product => product.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(product => new
            {
                Product = product,
                Available = product.Variants
                    .Where(variant => variant.IsActive)
                    .Sum(variant => variant.Stock!.OnHandQuantity - variant.Stock.ReservedQuantity),
                AnyHasEnough = product.Variants.Any(variant => variant.IsActive
                    && variant.Stock!.OnHandQuantity - variant.Stock.ReservedQuantity > variant.Stock.LowStockThreshold)
            })
            .Select(row => new AdminProductSummary(
                row.Product.Id,
                row.Product.Name,
                row.Product.NameAr,
                row.Product.Slug,
                ImageResponse.From(
                    baseUrl,
                    row.Product.Images
                        .Where(image => image.IsPrimary)
                        .Select(image => image.ImageKey)
                        .FirstOrDefault()),
                db.Brands
                    .Where(brand => brand.Id == row.Product.BrandId)
                    .Select(brand => new CatalogReference(brand.Id, brand.Name, brand.NameAr))
                    .FirstOrDefault(),
                row.Product.IsActive,
                row.Product.IsPublished,
                row.Product.Variants.Count,
                row.Product.Variants.Min(variant => variant.Price),
                row.Product.Variants.Max(variant => variant.Price),
                row.Available,
                StockLevel.OfProduct(row.Available, row.AnyHasEnough),
                row.Product.CreatedAt,
                row.Product.UpdatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<AdminProductSummary>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<AdminProductResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Products
            .Where(product => product.Id == id)
            .Select(ToResponse(images.BaseUrl))
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw CatalogErrors.ProductNotFound();

    public async Task<AdminProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken)
    {
        var id = await SaveAsync(async ct =>
        {
            var product = new Product
            {
                Name = request.Name.Trim(),
                Slug = await SlugPicker.PickAsync(db.Products.Select(other => other.Slug), request, ct)
            };
            await ApplyAsync(request, product, ct);
            db.Products.Add(product);
            await db.SaveChangesAsync(ct);
            return product.Id;
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task<AdminProductResponse> UpdateAsync(
        Guid id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        await SaveAsync(async ct =>
        {
            var product = await FindAsync(id, ct);
            if (!product.Version.AsSpan().SequenceEqual(request.Version))
            {
                throw CatalogErrors.ProductChanged();
            }

            if (!string.IsNullOrEmpty(request.Slug))
            {
                product.Slug = await SlugPicker.PickAsync(
                    db.Products.Where(other => other.Id != id).Select(other => other.Slug), request, ct);
            }

            await EnsureHaveNoHistoryAsync(
                product.Variants.Where(variant => request.Variants.All(kept => kept.Id != variant.Id)), ct);
            await ReleaseSkusAsync(product, request, ct);
            await ApplyAsync(request, product, ct);
            return await SaveChangedAsync(product, ct);
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task<AdminProductResponse> SetStatusAsync(
        Guid id, ProductStatusRequest request, CancellationToken cancellationToken)
    {
        await SaveAsync(async ct =>
        {
            var product = await FindAsync(id, ct);
            product.IsActive = request.IsActive ?? product.IsActive;
            product.IsPublished = request.IsPublished ?? product.IsPublished;
            product.EnsureVariantsAreValid();
            return await db.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        List<string> imageKeys = [];
        await SaveAsync(async ct =>
        {
            var product = await FindAsync(id, ct);
            await EnsureHaveNoHistoryAsync(product.Variants, ct);
            if (await db.CouponProducts.AnyAsync(link => link.ProductId == id, ct))
            {
                throw CatalogErrors.ProductHasCoupons();
            }

            imageKeys = await db.ProductImages
                .Where(image => image.ProductId == id)
                .Select(image => image.ImageKey)
                .ToListAsync(ct);
            db.Products.Remove(product);
            audit.Record(AuditActions.ProductDeleted, "Product", id, new
            {
                product.Name,
                product.Slug,
                Skus = product.Variants.Select(variant => variant.Sku)
            });
            return await db.SaveChangesAsync(ct);
        }, cancellationToken);
        await images.RemoveAsync(imageKeys);
    }

    private Expression<Func<Product, AdminProductResponse>> ToResponse(string baseUrl) => product => new AdminProductResponse(
        product.Id,
        product.Name,
        product.NameAr,
        product.Slug,
        product.Description,
        product.DescriptionAr,
        product.MetaTitle,
        product.MetaDescription,
        db.Brands
            .Where(brand => brand.Id == product.BrandId)
            .Select(brand => new CatalogReference(brand.Id, brand.Name, brand.NameAr))
            .FirstOrDefault(),
        product.Categories
            .OrderBy(category => category.Name)
            .ThenBy(category => category.Id)
            .Select(category => new CatalogReference(category.Id, category.Name, category.NameAr))
            .ToList(),
        product.IsActive,
        product.IsPublished,
        product.Variants
            .OrderBy(variant => variant.DisplayOrder)
            .Select(variant => new AdminVariantResponse(
                variant.Id,
                variant.Sku,
                variant.Price,
                variant.CompareAtPrice,
                variant.IsActive,
                variant.AttributeValues
                    .Join(
                        db.ProductAttributes,
                        value => value.AttributeId,
                        attribute => attribute.Id,
                        (value, attribute) => new { value, attribute })
                    .OrderBy(pair => pair.attribute.Name)
                    .Select(pair => new VariantAttributeResponse(
                        pair.attribute.Id,
                        pair.attribute.Name,
                        pair.attribute.NameAr,
                        pair.value.Value,
                        pair.value.ValueAr))
                    .ToList()))
            .ToList(),
        product.Images
            .OrderBy(image => image.DisplayOrder)
            .ThenBy(image => image.Id)
            .Select(image => new ProductImageResponse(
                image.Id, ImageResponse.From(baseUrl, image.ImageKey)!, image.IsPrimary))
            .ToList(),
        (double?)Math.Round(
            db.ProductReviews
                .Where(review => review.ProductId == product.Id && review.Status == ReviewStatus.Approved)
                .Average(review => (double?)review.Rating)!.Value,
            1),
        db.ProductReviews.Count(review =>
            review.ProductId == product.Id && review.Status == ReviewStatus.Approved),
        product.CreatedAt,
        product.UpdatedAt,
        product.Version);

    private async Task<IQueryable<Product>> FilterAsync(
        AdminProductQuery query, CancellationToken cancellationToken)
    {
        var products = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            products = products.Where(product =>
                product.Name.Contains(search)
                || product.NameAr!.Contains(search)
                || product.Variants.Any(variant => variant.Sku.Contains(search)));
        }

        if (query.CategoryId is { } categoryId)
        {
            var links = await db.Categories
                .Select(category => new CategoryLink(category.Id, category.ParentId))
                .ToListAsync(cancellationToken);
            var categoryIds = new CategoryHierarchy(links).WithDescendants(categoryId);
            products = products.Where(product =>
                product.Categories.Any(category => categoryIds.Contains(category.Id)));
        }

        if (query.BrandId is not null)
        {
            products = products.Where(product => product.BrandId == query.BrandId);
        }

        if (query.IsActive is not null)
        {
            products = products.Where(product => product.IsActive == query.IsActive);
        }

        if (query.IsPublished is not null)
        {
            products = products.Where(product => product.IsPublished == query.IsPublished);
        }

        return products;
    }

    private async Task<Product> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Products
            .Include(product => product.Categories)
            .Include(product => product.Variants).ThenInclude(variant => variant.AttributeValues)
            .AsSplitQuery()
            .SingleOrDefaultAsync(product => product.Id == id, cancellationToken)
            ?? throw CatalogErrors.ProductNotFound();

    private async Task ApplyAsync(ProductRequest request, Product product, CancellationToken cancellationToken)
    {
        if (request.BrandId is not null
            && !await db.Brands.AnyAsync(brand => brand.Id == request.BrandId, cancellationToken))
        {
            throw CatalogErrors.UnknownBrand();
        }

        product.Name = request.Name.Trim();
        product.NameAr = request.NameAr.TrimToNull();
        product.Description = request.Description.TrimToNull();
        product.DescriptionAr = request.DescriptionAr.TrimToNull();
        product.MetaTitle = request.MetaTitle.TrimToNull();
        product.MetaDescription = request.MetaDescription.TrimToNull();
        product.BrandId = request.BrandId;
        product.IsActive = request.IsActive;
        product.IsPublished = request.IsPublished;

        await SetCategoriesAsync(product, [.. request.CategoryIds.Distinct()], cancellationToken);
        SetVariants(product, request.Variants);
        product.EnsureVariantsAreValid();
        await EnsureAttributesExistAsync(product, cancellationToken);
        await EnsureSkusAreFreeAsync(product, cancellationToken);
    }

    private async Task SetCategoriesAsync(Product product, List<Guid> ids, CancellationToken cancellationToken)
    {
        var categories = await db.Categories
            .Where(category => ids.Contains(category.Id))
            .ToListAsync(cancellationToken);
        if (categories.Count != ids.Count)
        {
            throw CatalogErrors.UnknownCategory();
        }

        product.Categories.RemoveAll(category => !ids.Contains(category.Id));
        product.Categories.AddRange(categories.Except(product.Categories));
    }

    private static void SetVariants(Product product, IReadOnlyList<ProductVariantRequest> requests)
    {
        var existing = product.Variants.ToDictionary(variant => variant.Id);
        product.Variants.Clear();

        foreach (var (index, request) in requests.Index())
        {
            var sku = request.Sku.ToUpperInvariant();
            var variant = request.Id is { } id
                ? existing.GetValueOrDefault(id) ?? throw CatalogErrors.UnknownVariant()
                : new ProductVariant { Sku = sku, Stock = new InventoryItem() };
            variant.Sku = sku;
            variant.Price = request.Price;
            variant.CompareAtPrice = request.CompareAtPrice;
            variant.IsActive = request.IsActive;
            variant.DisplayOrder = index;
            SetAttributes(variant, request.Attributes);
            product.Variants.Add(variant);
        }
    }

    private static void SetAttributes(ProductVariant variant, IReadOnlyList<VariantAttributeRequest> requests)
    {
        variant.AttributeValues.RemoveAll(value => requests.All(request => request.AttributeId != value.AttributeId));

        foreach (var request in requests)
        {
            var text = request.Value.Trim();
            var value = variant.AttributeValues.Find(existing => existing.AttributeId == request.AttributeId);
            if (value is null)
            {
                value = new VariantAttributeValue { AttributeId = request.AttributeId, Value = text };
                variant.AttributeValues.Add(value);
            }

            value.Value = text;
            value.ValueAr = request.ValueAr.TrimToNull();
        }
    }

    private async Task EnsureAttributesExistAsync(Product product, CancellationToken cancellationToken)
    {
        // Every variant has the same attributes.
        var ids = product.Variants[0].AttributeValues.Select(value => value.AttributeId).ToList();
        if (await db.ProductAttributes.CountAsync(attribute => ids.Contains(attribute.Id), cancellationToken) != ids.Count)
        {
            throw CatalogErrors.UnknownAttribute();
        }
    }

    private async Task EnsureSkusAreFreeAsync(Product product, CancellationToken cancellationToken)
    {
        var skus = product.Variants.Select(variant => variant.Sku).ToList();
        var taken = await db.ProductVariants
            .Where(variant => variant.ProductId != product.Id && skus.Contains(variant.Sku))
            .Select(variant => variant.Sku)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);
        if (taken.Count > 0)
        {
            throw CatalogErrors.SkuTaken([.. skus.Index().Where(sku => taken.Contains(sku.Item))]);
        }
    }

    /// <summary>The stock movements must stay readable, so what they belong to can't be deleted.</summary>
    private async Task EnsureHaveNoHistoryAsync(
        IEnumerable<ProductVariant> deleted, CancellationToken cancellationToken)
    {
        var ids = deleted.Select(variant => variant.Id).ToList();
        var used = await db.ProductVariants
            .Where(variant => ids.Contains(variant.Id)
                && db.InventoryTransactions.Any(transaction => transaction.ProductVariantId == variant.Id))
            .OrderBy(variant => variant.DisplayOrder)
            .Select(variant => variant.Sku)
            .ToListAsync(cancellationToken);
        if (used.Count > 0)
        {
            throw InventoryErrors.VariantHasHistory(used);
        }
    }

    /// <summary>
    /// Lets two variants of the product swap their SKUs. The unique index is checked after every row, so the old SKUs
    /// have to be out of the way first.
    /// </summary>
    private async Task ReleaseSkusAsync(
        Product product, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        var requested = request.Variants
            .Where(variant => variant.Id is not null)
            .ToDictionary(variant => variant.Id!.Value, variant => variant.Sku.ToUpperInvariant());
        var moved = product.Variants
            .Where(variant => requested.TryGetValue(variant.Id, out var sku)
                && sku != variant.Sku
                && product.Variants.Exists(other => other.Sku == sku))
            .ToList();
        if (moved.Count == 0)
        {
            return;
        }

        var ids = moved.ConvertAll(variant => variant.Id);
        // No SKU can start with a tilde, so these are always free.
        await db.ProductVariants
            .Where(variant => ids.Contains(variant.Id))
            .ExecuteUpdateAsync(
                set => set.SetProperty(variant => variant.Sku, variant => "~" + variant.Id), cancellationToken);
        foreach (var variant in moved)
        {
            db.Entry(variant).Property(entity => entity.Sku).OriginalValue = $"~{variant.Id}";
        }
    }

    /// <summary>
    /// Saves the product's own row even when only its variants changed, because that is where the version is checked.
    /// </summary>
    private Task<int> SaveChangedAsync(Product product, CancellationToken cancellationToken)
    {
        db.Entry(product).Property(entity => entity.Name).IsModified = true;
        return db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Explains the changes other requests made after the checks.</summary>
    private async Task<T> SaveAsync<T>(Func<CancellationToken, Task<T>> change, CancellationToken cancellationToken)
    {
        try
        {
            return await db.InTransactionAsync(change, cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw CatalogErrors.ProductChanged(exception);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateIn(ProductConfiguration.SlugIndex))
        {
            throw CatalogErrors.SlugTaken(exception);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateIn(ProductVariantConfiguration.SkuIndex))
        {
            throw CatalogErrors.SkuTaken(exception);
        }
        catch (DbUpdateException exception) when (exception.IsViolationOf(InventoryConfiguration.TransactionVariantKey))
        {
            throw InventoryErrors.VariantHasHistory(exception);
        }
        catch (DbUpdateException exception) when (exception.IsViolationOf(CouponProductConfiguration.ProductKey))
        {
            throw CatalogErrors.ProductHasCoupons(exception);
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            throw CatalogErrors.CatalogChanged(exception);
        }
    }
}
