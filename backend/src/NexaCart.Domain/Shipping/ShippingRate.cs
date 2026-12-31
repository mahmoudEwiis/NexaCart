namespace NexaCart.Domain.Shipping;

/// <summary>What delivering an order to a governorate costs. The store doesn't deliver where there is none.</summary>
public sealed class ShippingRate
{
    public required int GovernorateId { get; init; }
    public Governorate? Governorate { get; private set; }

    /// <summary>Zero means that delivery is free there.</summary>
    public required decimal Price { get; set; }
}
