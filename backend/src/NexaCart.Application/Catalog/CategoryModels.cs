using FluentValidation;
using NexaCart.Application.Images;

namespace NexaCart.Application.Catalog;

/// <summary>
/// Without a slug, a new category gets one from its name, and an existing one keeps its own. The parent is null at the
/// top level.
/// </summary>
public sealed record CategoryRequest(
    string Name,
    string? NameAr = null,
    string? Slug = null,
    string? Description = null,
    string? DescriptionAr = null,
    Guid? ParentId = null,
    int DisplayOrder = 0,
    bool IsActive = true) : ICatalogItemRequest;

public sealed class CategoryRequestValidator : CatalogItemRequestValidator<CategoryRequest>
{
    public CategoryRequestValidator() =>
        RuleFor(request => request.DisplayOrder).InclusiveBetween(0, CatalogRules.MaxDisplayOrder);
}

/// <summary>What customers see. The Arabic texts are null until someone writes them.</summary>
public sealed record CategoryResponse(
    Guid Id,
    string Name,
    string? NameAr,
    string Slug,
    string? Description,
    string? DescriptionAr,
    ImageResponse? Image,
    IReadOnlyList<CategoryResponse> Children);

public sealed record AdminCategoryResponse(
    Guid Id,
    string Name,
    string? NameAr,
    string Slug,
    string? Description,
    string? DescriptionAr,
    ImageResponse? Image,
    Guid? ParentId,
    int DisplayOrder,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
