using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Shipping;

public static class AddressErrors
{
    /// <summary>Also used for addresses of other users, so the answer doesn't reveal which ids exist.</summary>
    public static NotFoundException NotFound() => new("address_not_found", "The address was not found");

    public static BusinessRuleException GovernorateNotFound() =>
        new("governorate_not_found", "The governorate was not found");

    public static BusinessRuleException TooMany() =>
        new("too_many_addresses", $"You can save up to {AddressRules.MaxPerUser} addresses");
}
