using NexaCart.Application.Images;

namespace NexaCart.Application.Catalog;

/// <summary>Without a slug, a new brand gets one from its name, and an existing one keeps its own.</summary>
public sealed record BrandRequest(
    string Name,
    string? NameAr = null,
    string? Slug = null,
    string? Description = null,
    string? DescriptionAr = null,
    bool IsActive = true) : ICatalogItemRequest;

public sealed class BrandRequestValidator : CatalogItemRequestValidator<BrandRequest>;

/// <summary>What customers see. The Arabic texts are null until someone writes them.</summary>
public sealed record BrandResponse(
    Guid Id, string Name, string? NameAr, string Slug, string? Description, string? DescriptionAr, ImageResponse? Logo);

public sealed record AdminBrandResponse(
    Guid Id,
    string Name,
    string? NameAr,
    string Slug,
    string? Description,
    string? DescriptionAr,
    ImageResponse? Logo,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
