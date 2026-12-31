using FluentValidation;
using NexaCart.Application.Users;

namespace NexaCart.Application.Shipping;

public static class AddressRules
{
    /// <summary>More than anyone needs, and it stops a script from filling the table.</summary>
    public const int MaxPerUser = 20;

    public const int CityMaxLength = 100;
    public const int StreetMaxLength = 200;
    public const int BuildingNumberMaxLength = 20;
    public const int AdditionalDetailsMaxLength = 500;
}

public sealed class AddressRequestValidator : AbstractValidator<AddressRequest>
{
    public AddressRequestValidator()
    {
        RuleFor(request => request.RecipientName).ValidFullName();
        RuleFor(request => request.PhoneNumber).ValidPhoneNumber();
        RuleFor(request => request.City).NotEmpty().MaximumLength(AddressRules.CityMaxLength);
        RuleFor(request => request.Street).NotEmpty().MaximumLength(AddressRules.StreetMaxLength);
        RuleFor(request => request.BuildingNumber).NotEmpty().MaximumLength(AddressRules.BuildingNumberMaxLength);
        RuleFor(request => request.AdditionalDetails).MaximumLength(AddressRules.AdditionalDetailsMaxLength);
    }
}
