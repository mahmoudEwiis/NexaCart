using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Notifications;

/// <summary>What a customer is told in the store. Everybody only gets their own.</summary>
public interface INotificationService
{
    /// <summary>Returns the notifications, the newest first.</summary>
    Task<PagedResult<NotificationResponse>> GetAllAsync(
        Guid userId, NotificationsQuery query, CancellationToken cancellationToken);

    Task<UnreadNotificationsResponse> CountUnreadAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Marks this notification and all older ones as read.</summary>
    Task<UnreadNotificationsResponse> ReadUntilAsync(Guid userId, Guid lastId, CancellationToken cancellationToken);

    /// <summary>Marks what is about one order as read.</summary>
    Task<UnreadNotificationsResponse> ReadOrderAsync(Guid userId, Guid orderId, CancellationToken cancellationToken);
}
