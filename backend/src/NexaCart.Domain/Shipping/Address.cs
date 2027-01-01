using NexaCart.Domain.Common;

namespace NexaCart.Domain.Shipping;

/// <summary>A place a customer saved to have orders delivered to. Orders keep their own copy of it.</summary>
public sealed class Address : IAuditable
{
    public Guid Id { get; private set; }
    public required Guid UserId { get; init; }
    public required string RecipientName { get; set; }
    public required string PhoneNumber { get; set; }
    public required int GovernorateId { get; set; }
    public Governorate? Governorate { get; private set; }
    public required string City { get; set; }
    public required string Street { get; set; }
    public required string BuildingNumber { get; set; }
    public string? AdditionalDetails { get; set; }

    /// <summary>A customer with addresses has exactly one default.</summary>
    public bool IsDefault { get; set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
}
