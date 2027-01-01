using FluentValidation;

namespace NexaCart.Application.Catalog;

public sealed record ProductAttributeRequest(string Name, string? NameAr = null);

public sealed class ProductAttributeRequestValidator : AbstractValidator<ProductAttributeRequest>
{
    public ProductAttributeRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(ProductRules.AttributeNameMaxLength);
        RuleFor(request => request.NameAr).MaximumLength(ProductRules.AttributeNameMaxLength);
    }
}

public sealed record ProductAttributeResponse(Guid Id, string Name, string? NameAr);
