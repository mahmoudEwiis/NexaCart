namespace NexaCart.Application.Shipping;

public sealed record GovernorateResponse(int Id, string NameEn, string NameAr);

public sealed record AddressRequest(
    string RecipientName,
    string PhoneNumber,
    int GovernorateId,
    string City,
    string Street,
    string BuildingNumber,
    string? AdditionalDetails = null);

public sealed record AddressResponse(
    Guid Id,
    string RecipientName,
    string PhoneNumber,
    GovernorateResponse Governorate,
    string City,
    string Street,
    string BuildingNumber,
    string? AdditionalDetails,
    bool IsDefault);
