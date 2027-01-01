using NexaCart.Domain.Catalog;
using NexaCart.Domain.Common;

namespace NexaCart.UnitTests.Catalog;

public class ProductTests
{
    private const int Color = 1;
    private const int Size = 2;

    [Fact]
    public void Product_without_choices_has_one_plain_variant() =>
        Product(Variant("MUG")).EnsureVariantsAreValid();

    [Fact]
    public void Different_combinations_are_allowed() =>
        Product(
            Variant("BLACK-S", (Color, "Black", "أسود"), (Size, "S", null)),
            Variant("BLACK-M", (Size, "M", null), (Color, "Black", "أسود")),
            Variant("WHITE-M", (Color, "White", null), (Size, "M", null))).EnsureVariantsAreValid();

    [Fact]
    public void Sku_must_be_unique() => AssertRejected(
        "duplicate_sku", Variant("TEE", (Size, "S", null)), Variant("tee", (Size, "M", null)));

    [Fact]
    public void Several_variants_need_attributes() =>
        AssertRejected("duplicate_variant", Variant("A"), Variant("B"));

    [Fact]
    public void Combination_must_be_unique() => AssertRejected(
        "duplicate_variant",
        Variant("A", (Color, "Black", null), (Size, "S", null)),
        Variant("B", (Size, "s", null), (Color, "black", null)));

    [Fact]
    public void Every_variant_needs_the_same_attributes() => AssertRejected(
        "variant_attributes_mismatch",
        Variant("A", (Color, "Black", null), (Size, "S", null)),
        Variant("B", (Color, "White", null)));

    [Theory]
    [InlineData("black", "أسود")]
    [InlineData("Black", "اسود")]
    [InlineData("Black", null)]
    public void Same_value_must_be_written_the_same_way(string value, string? valueAr) => AssertRejected(
        "variant_value_mismatch",
        Variant("A", (Color, "Black", "أسود"), (Size, "S", null)),
        Variant("B", (Color, value, valueAr), (Size, "M", null)));

    [Fact]
    public void Published_product_needs_an_active_variant()
    {
        var variant = Variant("MUG");
        variant.IsActive = false;
        var product = Product(variant);
        product.EnsureVariantsAreValid();

        product.IsPublished = true;

        Assert.Equal(
            "no_active_variant", Assert.Throws<BusinessRuleException>(product.EnsureVariantsAreValid).Code);
    }

    private static void AssertRejected(string code, params ProductVariant[] variants) =>
        Assert.Equal(
            code, Assert.Throws<BusinessRuleException>(Product(variants).EnsureVariantsAreValid).Code);

    private static Product Product(params ProductVariant[] variants)
    {
        var product = new Product { Name = "Product", Slug = "product" };
        product.Variants.AddRange(variants);
        return product;
    }

    private static ProductVariant Variant(string sku, params (int Id, string Value, string? ValueAr)[] values)
    {
        var variant = new ProductVariant { Sku = sku, Price = 100 };
        variant.AttributeValues.AddRange(values.Select(value =>
            new VariantAttributeValue { AttributeId = new Guid(value.Id, 0, 0, new byte[8]), Value = value.Value, ValueAr = value.ValueAr }));
        return variant;
    }
}
