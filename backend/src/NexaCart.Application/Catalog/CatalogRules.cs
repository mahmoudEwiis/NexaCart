using FluentValidation;
using NexaCart.Domain.Catalog;

namespace NexaCart.Application.Catalog;

/// <summary>What categories, brands and their requests have in common.</summary>
public interface ICatalogItemRequest
{
    string Name { get; }
    string? NameAr { get; }
    string? Slug { get; }
    string? Description { get; }
    string? DescriptionAr { get; }
}

public static class CatalogRules
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 1000;

    /// <summary>For the slugs that are sent.</summary>
    public const int SlugMaxLength = 100;

    /// <summary>Leaves room for the number that makes a generated slug unique.</summary>
    public const int StoredSlugMaxLength = SlugMaxLength + 20;

    public const int MaxDisplayOrder = 9999;
}

public abstract class CatalogItemRequestValidator<T> : AbstractValidator<T>
    where T : ICatalogItemRequest
{
    protected CatalogItemRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(CatalogRules.NameMaxLength);
        RuleFor(request => request.NameAr).MaximumLength(CatalogRules.NameMaxLength);
        RuleFor(request => request.Description).MaximumLength(CatalogRules.DescriptionMaxLength);
        RuleFor(request => request.DescriptionAr).MaximumLength(CatalogRules.DescriptionMaxLength);

        RuleFor(request => request.Slug)
            .MaximumLength(CatalogRules.SlugMaxLength)
            .Matches(Slug.Pattern)
            .WithErrorCode("slug")
            .WithMessage("Use lowercase English letters, digits and single hyphens, such as \"mens-shoes\".")
            .When(request => !string.IsNullOrEmpty(request.Slug));

        RuleFor(request => request.Slug)
            .Must(_ => false)
            .WithErrorCode("slug_required")
            .WithMessage("Enter a slug, because the name has no English letters to make one from.")
            .When(request => string.IsNullOrEmpty(request.Slug)
                && !string.IsNullOrWhiteSpace(request.Name)
                && Slug.From(request.Name).Length == 0);
    }
}
