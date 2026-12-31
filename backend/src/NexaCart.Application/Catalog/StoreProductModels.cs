using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;

namespace NexaCart.Application.Catalog;

public enum ProductSort
{
    /// <summary>The newest first. In a search, matching names come before matching descriptions.</summary>
    Newest,
    PriceAsc,
    PriceDesc
}

public sealed record ProductQuery : PageRequest
{
    /// <summary>Finds the products that have every word in their name, description, brand or SKU.</summary>
    public string? Search { get; init; }

    /// <summary>Includes the products of its subcategories.</summary>
    public int? CategoryId { get; init; }

    /// <summary>Finds the products of any of these brands.</summary>
    public IReadOnlyList<int>? BrandIds { get; init; }

    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    /// <summary>True for only the products with a reduced price.</summary>
    public bool OnSale { get; init; }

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
        RuleFor(query => query.Sort).IsInEnum();
    }
}

/// <summary>A category or brand with a page of its own.</summary>
public sealed record CatalogLink(int Id, string Name, string? NameAr, string Slug);

/// <summary>
/// A product in a list. The price is the lowest one, with the price it was reduced from, if any. The two prices are the
/// same when all variants cost the same.
/// </summary>
public sealed record ProductSummary(
    int Id,
    string Name,
    string? NameAr,
    string Slug,
    ImageResponse? Image,
    CatalogLink? Brand,
    decimal Price,
    decimal MaxPrice,
    decimal? CompareAtPrice);

/// <summary>Everything the page of a product shows. The variants are the ones on sale, in the order to show them.</summary>
public sealed record ProductDetails(
    int Id,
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
    IReadOnlyList<ProductImageResponse> Images);

public sealed record VariantResponse(
    int Id, string Sku, decimal Price, decimal? CompareAtPrice, IReadOnlyList<VariantAttributeResponse> Attributes);
