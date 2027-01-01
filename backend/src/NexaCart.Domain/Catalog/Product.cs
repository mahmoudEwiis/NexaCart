using NexaCart.Domain.Common;

namespace NexaCart.Domain.Catalog;

/// <summary>Something the store sells. Customers buy one of its variants, which have the price and the SKU.</summary>
public sealed class Product : IAuditable
{
    public Guid Id { get; private set; }
    public required string Name { get; set; }
    public string? NameAr { get; set; }
    public required string Slug { get; set; }
    public string? Description { get; set; }
    public string? DescriptionAr { get; set; }

    /// <summary>For search engines. The name is used when it is missing.</summary>
    public string? MetaTitle { get; set; }

    /// <summary>For search engines.</summary>
    public string? MetaDescription { get; set; }

    public Guid? BrandId { get; set; }

    /// <summary>False when the product is archived: it is kept for old orders, but no longer sold.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>False while the product is being prepared. Customers only see published, active products.</summary>
    public bool IsPublished { get; set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>Changes on every save, so an employee can't overwrite changes they haven't seen.</summary>
    public byte[] Version { get; private set; } = [];

    public List<Category> Categories { get; } = [];

    /// <summary>At least one. A product without choices has a single variant without attributes.</summary>
    public List<ProductVariant> Variants { get; } = [];

    public List<ProductImage> Images { get; } = [];

    /// <summary>Throws when customers couldn't tell the variants apart, or couldn't buy a published product.</summary>
    public void EnsureVariantsAreValid()
    {
        if (IsPublished && !Variants.Any(variant => variant.IsActive))
        {
            throw new BusinessRuleException(
                "no_active_variant", "A published product needs at least one active variant");
        }

        if (FindDuplicate(Variants.Select(variant => variant.Sku)) is { } sku)
        {
            throw new BusinessRuleException("duplicate_sku", $"The SKU {sku} is used by more than one variant");
        }

        if (Variants.Select(AttributeKey).Distinct().Count() > 1)
        {
            throw new BusinessRuleException(
                "variant_attributes_mismatch", "Every variant needs a value for the same attributes");
        }

        if (FindDuplicate(Variants.Select(ValueKey)) is not null)
        {
            throw new BusinessRuleException(
                "duplicate_variant", "Two variants have the same attribute values");
        }

        // "Black" and "black" would be shown to customers as two choices.
        var mixed = Variants
            .SelectMany(variant => variant.AttributeValues)
            .GroupBy(value => (value.AttributeId, Value: value.Value.ToUpperInvariant()))
            .FirstOrDefault(same => same.Select(value => (value.Value, value.ValueAr)).Distinct().Count() > 1);
        if (mixed is not null)
        {
            throw new BusinessRuleException(
                "variant_value_mismatch",
                $"Write \"{mixed.First().Value}\" and its Arabic translation the same way in every variant");
        }
    }

    private static string AttributeKey(ProductVariant variant) =>
        string.Join(',', variant.AttributeValues.Select(value => value.AttributeId).Order());

    private static string ValueKey(ProductVariant variant) =>
        string.Join('\0', variant.AttributeValues.OrderBy(value => value.AttributeId).Select(value => value.Value));

    private static string? FindDuplicate(IEnumerable<string> values) => values
        .GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
        .FirstOrDefault(same => same.Count() > 1)?.Key;
}
