using NexaCart.Domain.Orders;

namespace NexaCart.Domain.Notifications;

/// <summary>Tells a customer that something happened to an order, in the store and by email.</summary>
public sealed class Notification
{
    /// <summary>After that many emails that couldn't be sent, only the store tells it.</summary>
    public const int MaxEmailAttempts = 5;

    private Notification()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private init; }
    public Guid OrderId { get; private init; }
    public NotificationType Type { get; private init; }
    public DateTimeOffset CreatedAt { get; private init; }

    /// <summary>Null until the customer saw it in the store.</summary>
    public DateTimeOffset? ReadAt { get; private set; }

    /// <summary>When to send the email, or to try again. Null when there is nothing left to send.</summary>
    public DateTimeOffset? EmailDueAt { get; private set; }

    public int EmailAttempts { get; private set; }

    /// <summary>About the last change of an order, which has to be saved already.</summary>
    public static Notification About(Order order, DateTimeOffset now) => new()
    {
        UserId = order.UserId,
        OrderId = order.Id,
        Type = TypeOf(order.History[^1]),
        CreatedAt = now,
        EmailDueAt = now
    };

    private static NotificationType TypeOf(OrderStatusChange change) => change switch
    {
        { NewStatus: OrderStatus.Confirmed } => NotificationType.OrderConfirmed,
        { NewStatus: OrderStatus.Processing } => NotificationType.OrderProcessing,
        { NewStatus: OrderStatus.Shipped } => NotificationType.OrderShipped,
        { NewStatus: OrderStatus.Delivered } => NotificationType.OrderDelivered,
        { NewStatus: OrderStatus.Cancelled, ChangedByUserId: null } => NotificationType.OrderNotPaid,
        { NewStatus: OrderStatus.Cancelled } => NotificationType.OrderCancelled,
        { NewStatus: OrderStatus.Returned } => NotificationType.OrderReturned,
        _ => throw new ArgumentException($"Nobody is told that an order is {change.NewStatus}.", nameof(change))
    };
}
