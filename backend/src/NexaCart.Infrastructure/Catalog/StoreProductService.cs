using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Reviews;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Catalog;

internal sealed class StoreProductService(
    ApplicationDbContext db, StoreProducts storeProducts, ImageStore images) : IStoreProductService
{
    private const int MaxRelated = 8;

    public async Task<PagedResult<ProductSummary>> GetAllAsync(
        ProductQuery query, CancellationToken cancellationToken)
    {
        var words = SearchPattern.ForWords(query.Search);
        var products = Search(Filter(query), words);
        if (query.CategoryId is { } categoryId)
        {
            var categoryIds = await GetVisibleBranchAsync(categoryId, cancellationToken);
            products = products.Where(product =>
                product.Categories.Any(category => categoryIds.Contains(category.Id)));
        }

        var totalCount = await products.CountAsync(cancellationToken);
        var page = await Sort(products, query.Sort, words)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(storeProducts.ToSummary())
            .ToListAsync(cancellationToken);

        return new PagedResult<ProductSummary>(page, query.Page, query.PageSize, totalCount);
    }

    public Task<ProductDetails> GetAsync(Guid id, CancellationToken cancellationToken) =>
        GetDetailsAsync(product => product.Id == id, cancellationToken);

    public Task<ProductDetails> GetBySlugAsync(string slug, CancellationToken cancellationToken) =>
        GetDetailsAsync(product => product.Slug == slug, cancellationToken);

    public async Task<IReadOnlyList<ProductSummary>> GetRelatedAsync(Guid id, CancellationToken cancellationToken)
    {
        var visibleIds = (await GetVisibleCategoriesAsync(cancellationToken)).Visible();
        var categoryIds = await storeProducts.Visible()
            .Where(product => product.Id == id)
            .Select(product => product.Categories
                .Where(category => visibleIds.Contains(category.Id))
                .Select(category => category.Id)
                .ToList())
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw CatalogErrors.ProductNotFound();

        return await storeProducts.Visible()
            .Where(product => product.Id != id
                && product.Categories.Any(category => categoryIds.Contains(category.Id)))
            .OrderByDescending(product => product.Categories.Count(category => categoryIds.Contains(category.Id)))
            .ThenByDescending(product => product.CreatedAt)
            .ThenByDescending(product => product.Id)
            .Take(MaxRelated)
            .Select(storeProducts.ToSummary())
            .ToListAsync(cancellationToken);
    }

    private IQueryable<Product> Filter(ProductQuery query)
    {
        var products = storeProducts.Visible();

        if (query.BrandIds is { Count: > 0 } brandIds)
        {
            products = products.Where(product => db.Brands.Any(brand =>
                brand.Id == product.BrandId && brand.IsActive && brandIds.Contains(brand.Id)));
        }

        if (query.MinRating is { } minRating)
        {
            // Rounded like the rating that customers see.
            products = products.Where(product => Math.Round(
                db.ProductReviews
                    .Where(review => review.ProductId == product.Id && review.Status == ReviewStatus.Approved)
                    .Average(review => (double?)review.Rating)!.Value,
                1) >= minRating);
        }

        // One variant has to match all of these: a cheap one that is sold out doesn't help the customer.
        var (min, max) = (query.MinPrice ?? 0, query.MaxPrice ?? ProductRules.MaxPrice);
        var (onSale, inStock) = (query.OnSale, query.InStock);
        return products.Where(product => product.Variants.Any(variant =>
            variant.IsActive
            && variant.Price >= min
            && variant.Price <= max
            && (!onSale || variant.CompareAtPrice != null)
            && (!inStock || variant.Stock!.OnHandQuantity > variant.Stock.ReservedQuantity)));
    }

    private IQueryable<Product> Search(IQueryable<Product> products, IReadOnlyList<string> words)
    {
        foreach (var word in words)
        {
            products = products.Where(product =>
                EF.Functions.Like(EF.Functions.Collate(product.Name, SearchPattern.Collation), word)
                || EF.Functions.Like(EF.Functions.Collate(product.NameAr!, SearchPattern.Collation), word)
                || EF.Functions.Like(EF.Functions.Collate(product.Description!, SearchPattern.Collation), word)
                || EF.Functions.Like(EF.Functions.Collate(product.DescriptionAr!, SearchPattern.Collation), word)
                || product.Variants.Any(variant => variant.IsActive && EF.Functions.Like(variant.Sku, word))
                || db.Brands.Any(brand => brand.Id == product.BrandId
                    && brand.IsActive
                    && (EF.Functions.Like(EF.Functions.Collate(brand.Name, SearchPattern.Collation), word)
                        || EF.Functions.Like(EF.Functions.Collate(brand.NameAr!, SearchPattern.Collation), word))));
        }

        return products;
    }

    /// <summary>Ends with the id, so no product is on two pages or on none.</summary>
    private IQueryable<Product> Sort(
        IQueryable<Product> products, ProductSort sort, IReadOnlyList<string> words)
    {
        if (sort == ProductSort.PriceAsc)
        {
            return products
                .OrderBy(product => product.Variants.Where(variant => variant.IsActive).Min(variant => variant.Price))
                .ThenByDescending(product => product.CreatedAt)
                .ThenByDescending(product => product.Id);
        }

        if (sort == ProductSort.PriceDesc)
        {
            return products
                .OrderByDescending(product =>
                    product.Variants.Where(variant => variant.IsActive).Min(variant => variant.Price))
                .ThenByDescending(product => product.CreatedAt)
                .ThenByDescending(product => product.Id);
        }

        if (sort == ProductSort.BestSelling)
        {
            var sold = db.Orders
                .Where(order => order.Status != OrderStatus.Cancelled && order.Status != OrderStatus.Returned)
                .SelectMany(order => order.Items);
            // Counted once for all products: counting for each of them is slow in a big store.
            var sales = sold
                .Join(
                    db.ProductVariants,
                    item => item.ProductVariantId,
                    variant => variant.Id,
                    (item, variant) => new { variant.ProductId, item.Quantity })
                .GroupBy(item => item.ProductId)
                .Select(items => new { ProductId = items.Key, Quantity = items.Sum(item => item.Quantity) });
            return
                from product in products
                join sale in sales on product.Id equals sale.ProductId into matches
                from sale in matches.DefaultIfEmpty()
                orderby (int?)sale.Quantity ?? 0 descending, product.CreatedAt descending, product.Id descending
                select product;
        }

        if (words.Count == 0)
        {
            return products.OrderByDescending(product => product.CreatedAt).ThenByDescending(product => product.Id);
        }

        var first = words[0];
        return products
            .OrderByDescending(product =>
                EF.Functions.Like(EF.Functions.Collate(product.Name, SearchPattern.Collation), first)
                || EF.Functions.Like(EF.Functions.Collate(product.NameAr!, SearchPattern.Collation), first))
            .ThenByDescending(product => product.CreatedAt)
            .ThenByDescending(product => product.Id);
    }

    private async Task<ProductDetails> GetDetailsAsync(
        Expression<Func<Product, bool>> match, CancellationToken cancellationToken)
    {
        var baseUrl = images.BaseUrl;
        var visibleIds = (await GetVisibleCategoriesAsync(cancellationToken)).Visible();

        return await storeProducts.Visible()
            .Where(match)
            .Select(product => new ProductDetails(
                product.Id,
                product.Name,
                product.NameAr,
                product.Slug,
                product.Description,
                product.DescriptionAr,
                product.MetaTitle,
                product.MetaDescription,
                db.Brands
                    .Where(brand => brand.Id == product.BrandId && brand.IsActive)
                    .Select(brand => new CatalogLink(brand.Id, brand.Name, brand.NameAr, brand.Slug))
                    .FirstOrDefault(),
                product.Categories
                    .Where(category => visibleIds.Contains(category.Id))
                    .OrderBy(category => category.DisplayOrder)
                    .ThenBy(category => category.Id)
                    .Select(category => new CatalogLink(category.Id, category.Name, category.NameAr, category.Slug))
                    .ToList(),
                product.Variants
                    .Where(variant => variant.IsActive)
                    .OrderBy(variant => variant.DisplayOrder)
                    .Select(variant => VariantResponse.From(
                        variant.Id,
                        variant.Sku,
                        variant.Price,
                        variant.CompareAtPrice,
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
                            .ToList(),
                        variant.Stock!.OnHandQuantity - variant.Stock.ReservedQuantity,
                        variant.Stock.LowStockThreshold))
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
                    review.ProductId == product.Id && review.Status == ReviewStatus.Approved)))
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw CatalogErrors.ProductNotFound();
    }

    /// <summary>The category and its visible subcategories, or nothing when customers can't see it.</summary>
    private async Task<IReadOnlyList<Guid>> GetVisibleBranchAsync(Guid id, CancellationToken cancellationToken)
    {
        var categories = await GetVisibleCategoriesAsync(cancellationToken);
        return categories.Visible().Contains(id) ? categories.WithDescendants(id) : [];
    }

    private async Task<CategoryHierarchy> GetVisibleCategoriesAsync(CancellationToken cancellationToken) =>
        new(await db.Categories
            .Where(category => category.IsActive)
            .Select(category => new CategoryLink(category.Id, category.ParentId))
            .ToListAsync(cancellationToken));
}
