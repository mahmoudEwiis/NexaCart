namespace NexaCart.Domain.Notifications;

/// <summary>What happened. The store and the emails have the words for it, in the language of the reader.</summary>
public enum NotificationType
{
    OrderConfirmed,
    OrderProcessing,
    OrderShipped,
    OrderDelivered,
    OrderCancelled,

    /// <summary>The system cancelled it, because nobody paid.</summary>
    OrderNotPaid,

    OrderReturned
}
