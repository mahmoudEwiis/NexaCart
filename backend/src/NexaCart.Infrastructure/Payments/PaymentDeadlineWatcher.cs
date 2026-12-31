using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NexaCart.Application.Payments;

namespace NexaCart.Infrastructure.Payments;

/// <summary>Looks for unpaid orders again and again. Several servers can do it at the same time.</summary>
internal sealed partial class PaymentDeadlineWatcher(
    IServiceScopeFactory scopes,
    IOptions<PaymentOptions> options,
    TimeProvider clock,
    ILogger<PaymentDeadlineWatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.DeadlineCheckSeconds), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var cancelled = await scope.ServiceProvider.GetRequiredService<IPaymentDeadlines>()
                    .CancelOverdueAsync(stoppingToken);
                if (cancelled > 0)
                {
                    LogCancelled(logger, cancelled);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Such as a database that is away for a moment. The next round tries again.
                LogFailure(logger, exception);
            }
        }
    }

    [LoggerMessage(LogLevel.Information, "Cancelled {Count} orders that were not paid in time")]
    private static partial void LogCancelled(ILogger logger, int count);

    [LoggerMessage(LogLevel.Error, "Looking for unpaid orders failed")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
