using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NexaCart.Application.Notifications;
using NexaCart.Domain.Notifications;
using NexaCart.Infrastructure.Email;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Notifications;

/// <summary>
/// The notifications are saved together with the order, so an email is never lost, and never sent for a change that
/// wasn't saved.
/// </summary>
internal sealed partial class NotificationEmails(
    ApplicationDbContext db,
    IEmailSender sender,
    OrderEmails emails,
    TimeProvider clock,
    ILogger<NotificationEmails> logger) : INotificationEmails
{
    /// <summary>Longer than sending takes, so nobody sends what somebody else is still sending.</summary>
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(5);

    public async Task SendDueAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var dueIds = await db.Notifications
            .Where(notification => notification.EmailDueAt <= now)
            .OrderBy(notification => notification.CreatedAt)
            .Select(notification => notification.Id)
            .ToListAsync(cancellationToken);
        foreach (var id in dueIds)
        {
            if (await ClaimAsync(id, now, cancellationToken))
            {
                await SendAsync(id, cancellationToken);
            }
        }
    }

    /// <summary>Only one of several servers gets it. When that one stops, it is due again later.</summary>
    private async Task<bool> ClaimAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var nextTry = clock.GetUtcNow() + RetryAfter;
        return await db.Notifications
            .Where(notification => notification.Id == id && notification.EmailDueAt <= now)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(notification => notification.EmailDueAt, nextTry)
                    .SetProperty(notification => notification.EmailAttempts, notification => notification.EmailAttempts + 1),
                cancellationToken) > 0;
    }

    private async Task SendAsync(Guid id, CancellationToken cancellationToken)
    {
        var email = await (
            from notification in db.Notifications
            join user in db.Users on notification.UserId equals user.Id
            join order in db.Orders on notification.OrderId equals order.Id
            where notification.Id == id
            select new
            {
                notification.EmailAttempts,
                Content = new OrderEmail(
                    notification.Type,
                    user.Email!,
                    user.Language,
                    order.Id,
                    order.Number,
                    order.Shipment == null ? null : order.Shipment.CarrierName,
                    order.Shipment == null ? null : order.Shipment.TrackingNumber)
            }).SingleAsync(cancellationToken);
        try
        {
            await sender.SendAsync(emails.Create(email.Content), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailure(logger, exception, id, email.EmailAttempts, Notification.MaxEmailAttempts);
            if (email.EmailAttempts < Notification.MaxEmailAttempts)
            {
                return;
            }
        }

        // The email is out, so stopping the application now must not send it again.
        await db.Notifications
            .Where(notification => notification.Id == id)
            .ExecuteUpdateAsync(
                set => set.SetProperty(notification => notification.EmailDueAt, (DateTimeOffset?)null),
                CancellationToken.None);
    }

    [LoggerMessage(LogLevel.Error,
        "Sending the email of notification {NotificationId} failed (attempt {Attempt} of {MaxAttempts})")]
    private static partial void LogFailure(
        ILogger logger, Exception exception, Guid notificationId, int attempt, int maxAttempts);
}
