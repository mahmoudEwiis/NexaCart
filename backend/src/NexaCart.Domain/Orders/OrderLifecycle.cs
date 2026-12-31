namespace NexaCart.Domain.Orders;

/// <summary>What has to happen to the stock when the status of an order changes.</summary>
public enum OrderStockEffect
{
    None,

    /// <summary>Others can buy what was reserved.</summary>
    Release,

    /// <summary>What was released has to be reserved again.</summary>
    Reserve,

    /// <summary>What was reserved leaves the store.</summary>
    Deduct,

    /// <summary>What left the store is back.</summary>
    Restock
}

/// <summary>The only way an order can go, and who can move it. Placing an order reserves its stock.</summary>
public static class OrderLifecycle
{
    /// <summary>Returns what the change does to the stock, or null when it isn't allowed.</summary>
    public static OrderStockEffect? Find(
        OrderStatus from, OrderStatus to, PaymentMethod paymentMethod, OrderActor actor) =>
        (from, to, actor) switch
        {
            // An online order is confirmed by its payment, and never by hand.
            (OrderStatus.Pending, OrderStatus.Confirmed, OrderActor.Employee)
                when paymentMethod == PaymentMethod.CashOnDelivery => OrderStockEffect.None,
            (OrderStatus.Pending, OrderStatus.Confirmed, OrderActor.System)
                when paymentMethod == PaymentMethod.Online => OrderStockEffect.None,

            // The time to pay is over.
            (OrderStatus.Pending, OrderStatus.Cancelled, OrderActor.System)
                when paymentMethod == PaymentMethod.Online => OrderStockEffect.Release,
            // The payment came after all.
            (OrderStatus.Cancelled, OrderStatus.Confirmed, OrderActor.System)
                when paymentMethod == PaymentMethod.Online => OrderStockEffect.Reserve,
            (OrderStatus.Pending or OrderStatus.Confirmed, OrderStatus.Cancelled, OrderActor.Customer) =>
                OrderStockEffect.Release,
            (OrderStatus.Pending or OrderStatus.Confirmed or OrderStatus.Processing,
                OrderStatus.Cancelled, OrderActor.Employee) => OrderStockEffect.Release,

            (OrderStatus.Confirmed, OrderStatus.Processing, OrderActor.Employee) => OrderStockEffect.None,
            (OrderStatus.Processing, OrderStatus.Shipped, OrderActor.Employee) => OrderStockEffect.Deduct,
            (OrderStatus.Shipped, OrderStatus.Delivered, OrderActor.Employee) => OrderStockEffect.None,
            (OrderStatus.Shipped, OrderStatus.Returned, OrderActor.Employee) => OrderStockEffect.Restock,
            _ => null
        };

    /// <summary>Returns the statuses this actor can move the order to.</summary>
    public static IReadOnlyList<OrderStatus> NextFor(
        OrderStatus from, PaymentMethod paymentMethod, OrderActor actor) =>
        [.. Enum.GetValues<OrderStatus>().Where(to => Find(from, to, paymentMethod, actor) is not null)];
}
