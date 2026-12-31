namespace NexaCart.Domain.Orders;

/// <summary>Who brings the order to the customer. When it left and arrived is in the order's history.</summary>
public sealed class OrderShipment
{
    /// <summary>A shipping company, or somebody who works for the store.</summary>
    public required string CarrierName { get; init; }

    /// <summary>Null when the carrier doesn't use one.</summary>
    public string? TrackingNumber { get; init; }
}
