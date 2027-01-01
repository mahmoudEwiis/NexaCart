using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Application.Inventory;
using NexaCart.Domain.Reviews;

namespace NexaCart.Application.Catalog;

public enum ProductSort
{
    /// <summary>The newest first. In a search, matching names come before matching descriptions.</summary>
    Newest,
    PriceAsc,
    PriceDesc,

    /// <summary>The most pieces ordered first. Cancelled and returned orders don't count.</summary>
    BestSelling
}

public sealed record ProductQuery : PageRequest
{
    /// <summary>Finds the products that have every word in their name, description, brand or SKU.</summary>
    public string? Search { get; init; }

    /// <summary>Includes the products of its subcategories.</summary>
    public Guid? CategoryId { get; init; }

    /// <summary>Finds the products of any of these brands.</summary>
    public IReadOnlyList<Guid>? BrandIds { get; init; }

    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    /// <summary>True for only the products with a reduced price.</summary>
    public bool OnSale { get; init; }

    /// <summary>True for only the products that can be bought right now.</summary>
    public bool InStock { get; init; }

    /// <summary>Finds the products with at least this many stars on average.</summary>
    public int? MinRating { get; init; }

    public ProductSort Sort { get; init; }
}

public sealed class ProductQueryValidator : PageRequestValidator<ProductQuery>
{
    private const int MaxBrands = 50;

    public ProductQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(CatalogRules.NameMaxLength);
        RuleFor(query => query.BrandIds)
            .Must(ids => ids!.Count <= MaxBrands)
            .WithErrorCode("too_many")
            .WithMessage($"Choose up to {MaxBrands} brands.")
            .When(query => query.BrandIds is not null);
        RuleFor(query => query.MinPrice).GreaterThanOrEqualTo(0);
        RuleFor(query => query.MaxPrice).GreaterThanOrEqualTo(0);
        RuleFor(query => query.MaxPrice)
            .GreaterThanOrEqualTo(query => query.MinPrice)
            .When(query => query.MinPrice is not null);
        RuleFor(query => query.MinRating).InclusiveBetween(ProductReview.MinRating, ProductReview.MaxRating);
        RuleFor(query => query.Sort).IsInEnum();
    }
}

/// <summary>A category or brand with a page of its own.</summary>
public sealed record CatalogLink(Guid Id, string Name, string? NameAr, string Slug);

/// <summary>
/// A product in a list. The price is the lowest one, with the price it was reduced from, if any. The two prices are the
/// same when all variants cost the same. It is in stock while at least one variant is. VariantId is the only variant, or
/// null when the customer has to choose one. The rating is the average of the approved reviews, with one decimal, or null
/// without any.
/// </summary>
public sealed record ProductSummary(
    Guid Id,
    string Name,
    string? NameAr,
    string Slug,
    ImageResponse? Image,
    CatalogLink? Brand,
    decimal Price,
    decimal MaxPrice,
    decimal? CompareAtPrice,
    bool InStock,
    Guid? VariantId,
    double? Rating,
    int ReviewCount);

/// <summary>Everything the page of a product shows. The variants are the ones on sale, in the order to show them.</summary>
public sealed record ProductDetails(
    Guid Id,
    string Name,
    string? NameAr,
    string Slug,
    string? Description,
    string? DescriptionAr,
    string? MetaTitle,
    string? MetaDescription,
    CatalogLink? Brand,
    IReadOnlyList<CatalogLink> Categories,
    IReadOnlyList<VariantResponse> Variants,
    IReadOnlyList<ProductImageResponse> Images,
    double? Rating,
    int ReviewCount);

/// <summary>How many are left is only told when there are few, so nobody can follow the sales of the store.</summary>
public sealed record VariantResponse(
    Guid Id,
    string Sku,
    decimal Price,
    decimal? CompareAtPrice,
    IReadOnlyList<VariantAttributeResponse> Attributes,
    StockStatus Stock,
    int? QuantityLeft)
{
    public static VariantResponse From(
        Guid id,
        string sku,
        decimal price,
        decimal? compareAtPrice,
        IReadOnlyList<VariantAttributeResponse> attributes,
        int available,
        int lowStockThreshold)
    {
        var stock = StockLevel.Of(available, lowStockThreshold);
        return new VariantResponse(
            id, sku, price, compareAtPrice, attributes, stock, stock == StockStatus.LowStock ? available : null);
    }
}
