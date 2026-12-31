namespace NexaCart.Domain.Orders;

/// <summary>Where an order is. Whether it is paid is a separate question. The names are stored, so never rename one.</summary>
public enum OrderStatus
{
    /// <summary>Placed. Waits for the store, or for the online payment.</summary>
    Pending,

    /// <summary>The store accepted it, or it was paid online.</summary>
    Confirmed,

    /// <summary>Being prepared.</summary>
    Processing,

    /// <summary>On its way to the customer.</summary>
    Shipped,

    /// <summary>The customer has it. Returning something later doesn't change this.</summary>
    Delivered,

    /// <summary>Stopped before it left the store.</summary>
    Cancelled,

    /// <summary>The customer didn't accept the delivery, so everything came back.</summary>
    Returned
}
