using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Application.Inventory;

namespace NexaCart.Application.Catalog;

/// <summary>Without a slug, a new product gets one from its name, and an existing one keeps its own.</summary>
public record ProductRequest : ICatalogItemRequest
{
    public string Name { get; init; } = "";

    public string? NameAr { get; init; }

    public string? Slug { get; init; }

    public string? Description { get; init; }

    public string? DescriptionAr { get; init; }

    public string? MetaTitle { get; init; }

    public string? MetaDescription { get; init; }

    public Guid? BrandId { get; init; }

    public IReadOnlyList<Guid> CategoryIds { get; init; } = [];

    public bool IsActive { get; init; } = true;

    /// <summary>Customers don't see the product until it is published.</summary>
    public bool IsPublished { get; init; }

    /// <summary>
    /// All the variants, in the order to show them. A product without choices has one variant without attributes.
    /// </summary>
    public IReadOnlyList<ProductVariantRequest> Variants { get; init; } = [];
}

/// <summary>Variants with an id are changed, those without one are added, and those left out are deleted.</summary>
public sealed record UpdateProductRequest : ProductRequest
{
    /// <summary>The version that was read. The change is refused when someone else saved the product since.</summary>
    public byte[] Version { get; init; } = [];
}

public sealed record ProductVariantRequest
{
    /// <summary>Null for a new variant.</summary>
    public Guid? Id { get; init; }

    public string Sku { get; init; } = "";

    public decimal Price { get; init; }

    /// <summary>The price before the reduction, if there is one.</summary>
    public decimal? CompareAtPrice { get; init; }

    public bool IsActive { get; init; } = true;

    public IReadOnlyList<VariantAttributeRequest> Attributes { get; init; } = [];
}

public sealed record VariantAttributeRequest(Guid AttributeId, string Value, string? ValueAr = null);

/// <summary>Changes only what is sent.</summary>
public sealed record ProductStatusRequest(bool? IsActive = null, bool? IsPublished = null);

public abstract class ProductRequestValidatorBase<T> : CatalogItemRequestValidator<T>
    where T : ProductRequest
{
    protected ProductRequestValidatorBase()
        : base(ProductRules.NameMaxLength, ProductRules.DescriptionMaxLength)
    {
        RuleFor(request => request.MetaTitle).MaximumLength(ProductRules.MetaTitleMaxLength);
        RuleFor(request => request.MetaDescription).MaximumLength(ProductRules.MetaDescriptionMaxLength);
        RuleFor(request => request.CategoryIds).Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(ids => ids.Count <= ProductRules.MaxCategories)
            .WithErrorCode("too_many")
            .WithMessage($"Choose up to {ProductRules.MaxCategories} categories.");
        RuleFor(request => request.Variants).Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(variants => variants.Count <= ProductRules.MaxVariants)
            .WithErrorCode("too_many")
            .WithMessage($"A product can have up to {ProductRules.MaxVariants} variants.")
            .Must(variants => HasNoDuplicates(variants.Where(variant => variant?.Id is not null).Select(variant => variant.Id)))
            .WithErrorCode("duplicate")
            .WithMessage("The same variant was sent twice.");
        RuleForEach(request => request.Variants).NotNull().SetValidator(new ProductVariantRequestValidator());
    }

    internal static bool HasNoDuplicates<TValue>(IEnumerable<TValue> values)
    {
        var seen = new HashSet<TValue>();
        return values.All(seen.Add);
    }
}

public sealed class ProductRequestValidator : ProductRequestValidatorBase<ProductRequest>;

public sealed class UpdateProductRequestValidator : ProductRequestValidatorBase<UpdateProductRequest>
{
    public UpdateProductRequestValidator() => RuleFor(request => request.Version).NotEmpty();
}

public sealed class ProductVariantRequestValidator : AbstractValidator<ProductVariantRequest>
{
    public ProductVariantRequestValidator()
    {
        RuleFor(variant => variant.Sku).Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(ProductRules.SkuMaxLength)
            .Matches(ProductRules.SkuPattern)
            .WithErrorCode("sku")
            .WithMessage("Use English letters and digits, separated by single hyphens, dots or underscores.");
        RuleFor(variant => variant.Price)
            .GreaterThan(0).LessThanOrEqualTo(ProductRules.MaxPrice).PrecisionScale(18, 2, true);
        RuleFor(variant => variant.CompareAtPrice)
            .GreaterThan(variant => variant.Price).LessThanOrEqualTo(ProductRules.MaxPrice).PrecisionScale(18, 2, true);
        RuleFor(variant => variant.Attributes).Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(attributes => attributes.Count <= ProductRules.MaxAttributes)
            .WithErrorCode("too_many")
            .WithMessage($"A variant can have up to {ProductRules.MaxAttributes} attributes.")
            .Must(attributes => ProductRequestValidator.HasNoDuplicates(
                attributes.Where(attribute => attribute is not null).Select(attribute => attribute.AttributeId)))
            .WithErrorCode("duplicate")
            .WithMessage("A variant can have one value for each attribute.");
        RuleForEach(variant => variant.Attributes).NotNull().ChildRules(attribute =>
        {
            attribute.RuleFor(value => value.Value).NotEmpty().MaximumLength(ProductRules.AttributeValueMaxLength);
            attribute.RuleFor(value => value.ValueAr).MaximumLength(ProductRules.AttributeValueMaxLength);
        });
    }
}

public sealed record AdminProductQuery : PageRequest
{
    /// <summary>A part of the name, in either language, or of a SKU.</summary>
    public string? Search { get; init; }

    /// <summary>Includes the products of its subcategories.</summary>
    public Guid? CategoryId { get; init; }

    public Guid? BrandId { get; init; }

    public bool? IsActive { get; init; }

    public bool? IsPublished { get; init; }
}

public sealed class AdminProductQueryValidator : PageRequestValidator<AdminProductQuery>
{
    public AdminProductQueryValidator() =>
        RuleFor(query => query.Search).MaximumLength(ProductRules.NameMaxLength);
}

/// <summary>A category or brand that a product belongs to.</summary>
public sealed record CatalogReference(Guid Id, string Name, string? NameAr);

/// <summary>Available is what can be sold of all the active variants together.</summary>
public sealed record AdminProductSummary(
    Guid Id,
    string Name,
    string? NameAr,
    string Slug,
    ImageResponse? Image,
    CatalogReference? Brand,
    bool IsActive,
    bool IsPublished,
    int VariantCount,
    decimal MinPrice,
    decimal MaxPrice,
    int Available,
    StockStatus StockStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

/// <summary>
/// Send the version back with the changes. The rating is the average of the approved reviews, or null without any.
/// </summary>
public sealed record AdminProductResponse(
    Guid Id,
    string Name,
    string? NameAr,
    string Slug,
    string? Description,
    string? DescriptionAr,
    string? MetaTitle,
    string? MetaDescription,
    CatalogReference? Brand,
    IReadOnlyList<CatalogReference> Categories,
    bool IsActive,
    bool IsPublished,
    IReadOnlyList<AdminVariantResponse> Variants,
    IReadOnlyList<ProductImageResponse> Images,
    double? Rating,
    int ReviewCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    byte[] Version);

public sealed record AdminVariantResponse(
    Guid Id,
    string Sku,
    decimal Price,
    decimal? CompareAtPrice,
    bool IsActive,
    IReadOnlyList<VariantAttributeResponse> Attributes);

public sealed record VariantAttributeResponse(
    Guid AttributeId, string Name, string? NameAr, string Value, string? ValueAr);
