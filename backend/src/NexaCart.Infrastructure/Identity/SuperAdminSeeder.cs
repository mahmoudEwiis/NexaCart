using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NexaCart.Application.Common.Exceptions;
using NexaCart.Application.Users;

namespace NexaCart.Infrastructure.Identity;

/// <summary>
/// Creates the super admin from the configuration when the store has none. Once it exists, the settings do nothing
/// and can be removed.
/// </summary>
internal sealed partial class SuperAdminSeeder(
    IServiceScopeFactory scopes, IOptions<SuperAdminOptions> options, ILogger<SuperAdminSeeder> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Email) || string.IsNullOrWhiteSpace(settings.Password))
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        try
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            if ((await users.GetUsersInRoleAsync(Roles.SuperAdmin)).Count > 0)
            {
                return;
            }

            await scope.ServiceProvider.GetRequiredService<UserCreator>().CreateAsync(
                new ApplicationUser { FullName = settings.FullName, Email = settings.Email, EmailConfirmed = true },
                settings.Password,
                Roles.SuperAdmin,
                cancellationToken);
            LogCreated(logger);
        }
        catch (ConflictException)
        {
            // Never promotes it: anyone could have registered that email first.
            LogEmailTaken(logger);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The store works without it, and the next start tries again.
            LogFailure(logger, exception);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(LogLevel.Information, "Created the super admin. Remove SuperAdmin:Password from the configuration")]
    private static partial void LogCreated(ILogger logger);

    [LoggerMessage(LogLevel.Error, "The super admin was not created: SuperAdmin:Email already has another account")]
    private static partial void LogEmailTaken(ILogger logger);

    [LoggerMessage(LogLevel.Error, "The super admin was not created")]
    private static partial void LogFailure(ILogger logger, Exception exception);
}
