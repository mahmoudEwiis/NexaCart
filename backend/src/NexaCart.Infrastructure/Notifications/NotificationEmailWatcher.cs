using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NexaCart.Application.Notifications;
using NexaCart.Infrastructure.Email;

namespace NexaCart.Infrastructure.Notifications;

/// <summary>Looks for notifications that wait for their email again and again.</summary>
internal sealed partial class NotificationEmailWatcher(
    IServiceScopeFactory scopes,
    IOptions<EmailOptions> options,
    TimeProvider clock,
    ILogger<NotificationEmailWatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.CheckSeconds), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<INotificationEmails>().SendDueAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Such as a database that is away for a moment. The next round tries again.
                LogFailure(logger, exception);
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "A round of notification emails failed")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
