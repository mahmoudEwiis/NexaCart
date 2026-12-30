using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace NexaCart.Infrastructure.Email;

/// <summary>Sends the queued emails one at a time.</summary>
internal sealed partial class EmailDispatcher(EmailQueue queue, IEmailSender sender, ILogger<EmailDispatcher> logger)
    : BackgroundService
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.ReadAllAsync(stoppingToken))
        {
            await SendAsync(message, stoppingToken);
        }
    }

    private async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await sender.SendAsync(message, cancellationToken);
                return;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // The body has a private link, so only the name is logged.
                LogFailure(logger, exception, message.Name, attempt, MaxAttempts);
            }

            if (attempt < MaxAttempts)
            {
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "Sending {EmailName} failed (attempt {Attempt} of {MaxAttempts})")]
    private static partial void LogFailure(
        ILogger logger, Exception exception, string emailName, int attempt, int maxAttempts);
}
