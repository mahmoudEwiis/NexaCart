namespace NexaCart.Domain.Orders;

/// <summary>Who changes an order.</summary>
public enum OrderActor
{
    /// <summary>The customer who placed it.</summary>
    Customer,

    /// <summary>An employee who is allowed to change orders.</summary>
    Employee,

    /// <summary>Nobody: a payment arrived, or didn't arrive in time.</summary>
    System
}
