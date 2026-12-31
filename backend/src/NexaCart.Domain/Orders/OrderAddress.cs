namespace NexaCart.Domain.Orders;

/// <summary>Where an order goes. A copy, because the customer can change or delete the saved address.</summary>
public sealed class OrderAddress
{
    public required string RecipientName { get; init; }
    public required string PhoneNumber { get; init; }
    public required string GovernorateName { get; init; }
    public required string GovernorateNameAr { get; init; }
    public required string City { get; init; }
    public required string Street { get; init; }
    public required string BuildingNumber { get; init; }
    public string? AdditionalDetails { get; init; }
}
