using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NexaCart.Application.Payments;

namespace NexaCart.Infrastructure.Payments;

/// <summary>
/// Looks for open payments, unpaid orders and open refunds again and again. Several servers can do it at the same time.
/// </summary>
internal sealed partial class PaymentWatcher(
    IServiceScopeFactory scopes,
    IOptions<PaymentOptions> options,
    TimeProvider clock,
    ILogger<PaymentWatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.CheckSeconds), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            // First, so an order that was paid at the last moment isn't cancelled.
            await RunAsync<IPaymentWebhooks>(webhooks => webhooks.AskAsync(stoppingToken), stoppingToken);
            await RunAsync<IPaymentDeadlines>(async deadlines =>
            {
                var cancelled = await deadlines.CancelOverdueAsync(stoppingToken);
                if (cancelled > 0)
                {
                    LogCancelled(logger, cancelled);
                }
            }, stoppingToken);
            await RunAsync<IRefundService>(refunds => refunds.ProcessAsync(stoppingToken), stoppingToken);
        }
    }

    private async Task RunAsync<TService>(Func<TService, Task> action, CancellationToken stoppingToken)
        where TService : notnull
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await action(scope.ServiceProvider.GetRequiredService<TService>());
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            // Such as a database that is away for a moment. The next round tries again.
            LogFailure(logger, exception, typeof(TService).Name);
        }
    }

    [LoggerMessage(LogLevel.Information, "Cancelled {Count} orders that were not paid in time")]
    private static partial void LogCancelled(ILogger logger, int count);

    [LoggerMessage(LogLevel.Error, "A round of {Service} failed")]
    private static partial void LogFailure(ILogger logger, Exception exception, string service);
}
