namespace NexaCart.Domain.Orders;

/// <summary>How the customer chose to pay. The names are stored, so never rename one.</summary>
public enum PaymentMethod
{
    CashOnDelivery,
    Online
}
