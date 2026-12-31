using NexaCart.Application.Common.Exceptions;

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
}
