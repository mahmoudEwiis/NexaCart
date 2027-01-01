using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Notifications;
using NexaCart.Domain.Notifications;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Notifications;

internal sealed class NotificationService(ApplicationDbContext db, TimeProvider clock) : INotificationService
{
    public async Task<PagedResult<NotificationResponse>> GetAllAsync(
        Guid userId, NotificationsQuery query, CancellationToken cancellationToken)
    {
        var notifications = db.Notifications.Where(notification => notification.UserId == userId);
        var totalCount = await notifications.CountAsync(cancellationToken);
        var page = await (
            from notification in notifications
            join order in db.Orders on notification.OrderId equals order.Id
            orderby notification.CreatedAt descending, notification.Id
            select new NotificationResponse(
                notification.Id,
                notification.Type,
                order.Id,
                order.Number,
                notification.ReadAt != null,
                notification.CreatedAt))
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<NotificationResponse>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<UnreadNotificationsResponse> CountUnreadAsync(Guid userId, CancellationToken cancellationToken) =>
        new(await Unread(userId).CountAsync(cancellationToken));

    public Task<UnreadNotificationsResponse> ReadUntilAsync(
        Guid userId, Guid lastId, CancellationToken cancellationToken) =>
        ReadAsync(
            userId,
            notification => db.Notifications.Any(last => last.Id == lastId
                && last.UserId == userId
                && notification.CreatedAt <= last.CreatedAt),
            cancellationToken);

    public Task<UnreadNotificationsResponse> ReadOrderAsync(
        Guid userId, Guid orderId, CancellationToken cancellationToken) =>
        ReadAsync(userId, notification => notification.OrderId == orderId, cancellationToken);

    private async Task<UnreadNotificationsResponse> ReadAsync(
        Guid userId, Expression<Func<Notification, bool>> which, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await Unread(userId)
            .Where(which)
            .ExecuteUpdateAsync(
                set => set.SetProperty(notification => notification.ReadAt, now), cancellationToken);
        return await CountUnreadAsync(userId, cancellationToken);
    }

    private IQueryable<Notification> Unread(Guid userId) =>
        db.Notifications.Where(notification => notification.UserId == userId && notification.ReadAt == null);
}
