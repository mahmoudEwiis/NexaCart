using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Catalog;

public static class CatalogErrors
{
    public static NotFoundException CategoryNotFound() => new("category_not_found", "The category was not found");

    public static NotFoundException BrandNotFound() => new("brand_not_found", "The brand was not found");

    public static ConflictException SlugTaken(Exception? innerException = null) =>
        new("slug_taken", "The slug is already used", innerException);

    public static ConflictException BrandNameTaken(Exception? innerException = null) =>
        new("brand_name_taken", "A brand with this name already exists", innerException);

    public static ConflictException CategoryHasChildren() =>
        new("category_has_children", "Move or delete the subcategories first");

    public static ConflictException CategoryHasProducts(Exception? innerException = null) =>
        new("category_has_products", "Remove the category from its products first", innerException);

    public static ConflictException CategoryHasCoupons(Exception? innerException = null) =>
        new("category_has_coupons", "Remove the category from its coupons first", innerException);

    public static ConflictException ProductHasCoupons(Exception? innerException = null) =>
        new("product_has_coupons", "Remove the product from its coupons first", innerException);

    public static ConflictException BrandHasProducts(Exception? innerException = null) =>
        new("brand_has_products", "Remove the brand from its products first", innerException);

    public static NotFoundException AttributeNotFound() => new("attribute_not_found", "The attribute was not found");

    public static ConflictException AttributeNameTaken(Exception innerException) =>
        new("attribute_name_taken", "An attribute with this name already exists", innerException);

    public static ConflictException AttributeInUse(Exception innerException) =>
        new("attribute_in_use", "Remove the attribute from the products that use it first", innerException);

    public static NotFoundException ProductNotFound() => new("product_not_found", "The product was not found");

    public static ConflictException ProductChanged(Exception? innerException = null) => new(
        "product_changed", "Someone else changed the product. Load it again before saving", innerException);

    /// <param name="skus">The taken ones, and the place of their variant in the request.</param>
    public static ConflictException SkuTaken(IReadOnlyCollection<(int Index, string Sku)> skus) =>
        new("sku_taken", $"Already used by another product: {string.Join(", ", skus.Select(taken => taken.Sku))}")
        {
            Fields = [.. skus.Select(taken => $"variants[{taken.Index}].sku")]
        };

    /// <summary>Only the database noticed it, so nobody knows which one.</summary>
    public static ConflictException SkuTaken(Exception innerException) =>
        new("sku_taken", "A SKU is already used", innerException);

    /// <summary>Something the product refers to was deleted while it was being saved.</summary>
    public static ConflictException CatalogChanged(Exception innerException) => new(
        "catalog_changed", "A brand, category or attribute was just deleted. Load the product again", innerException);

    public static NotFoundException ImageNotFound() => new("image_not_found", "The image was not found");

    public static BusinessRuleException TooManyImages() =>
        new("too_many_images", $"A product can have up to {ProductRules.MaxImages} images");

    public static ConflictException ImagesChanged() =>
        new("images_changed", "The images were changed meanwhile. Load the product again");

    // A request that refers to something unknown breaks a rule: the address itself was found.
    public static BusinessRuleException UnknownBrand() => new("brand_not_found", "The brand was not found");

    public static BusinessRuleException UnknownCategory() => new("category_not_found", "A category was not found");

    public static BusinessRuleException UnknownAttribute() => new("attribute_not_found", "An attribute was not found");

    public static BusinessRuleException UnknownVariant() =>
        new("variant_not_found", "A variant does not belong to this product");
}
