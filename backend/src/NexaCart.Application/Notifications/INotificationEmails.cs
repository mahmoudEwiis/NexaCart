namespace NexaCart.Application.Notifications;

public interface INotificationEmails
{
    /// <summary>
    /// Sends the emails that are due. What can't be sent is tried again later. Several servers can do it at the
    /// same time.
    /// </summary>
    Task SendDueAsync(CancellationToken cancellationToken);
}
