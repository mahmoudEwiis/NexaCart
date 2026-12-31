using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Identity;

/// <summary>Opens and closes accounts, of customers and employees.</summary>
internal sealed class AccountStatus(
    ApplicationDbContext db, SessionService sessions, IAuditLog audit, TimeProvider clock)
{
    /// <summary>The name of users in the audit log.</summary>
    public const string EntityName = "User";

    private sealed record StatusDetails(string? Reason);

    /// <summary>
    /// Deactivating ends all sessions. Repeating it changes nothing. Call it inside a transaction, after checking that
    /// it is allowed.
    /// </summary>
    /// <param name="userId">Whose account.</param>
    /// <param name="request">What to do.</param>
    /// <param name="action">One of <see cref="AuditActions"/>.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task ChangeAsync(
        int userId, AccountStatusRequest request, string action, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var stamp = Guid.NewGuid().ToString();
        // The stamp makes Identity refuse to save a user that it loaded before this change.
        var changed = await db.Users
            .Where(user => user.Id == userId && user.IsActive != request.IsActive)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(user => user.IsActive, request.IsActive)
                    .SetProperty(user => user.ConcurrencyStamp, stamp)
                    .SetProperty(user => user.UpdatedAt, now),
                cancellationToken) > 0;
        if (!changed)
        {
            return;
        }

        if (!request.IsActive)
        {
            await sessions.RevokeAllAsync(userId, exceptId: null, cancellationToken);
        }

        audit.Record(action, EntityName, userId, new StatusDetails(request.Reason.TrimToNull()));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Finds who closed the account last, and why.</summary>
    public async Task<DeactivationResponse?> FindDeactivationAsync(int userId, CancellationToken cancellationToken)
    {
        var entityId = userId.ToString(CultureInfo.InvariantCulture);
        var entry = await db.AuditLogs
            .Where(entry => entry.EntityName == EntityName
                && entry.EntityId == entityId
                && (entry.Action == AuditActions.CustomerDeactivated
                    || entry.Action == AuditActions.EmployeeDeactivated))
            .OrderByDescending(entry => entry.Id)
            .Select(entry => new
            {
                entry.Details,
                entry.CreatedAt,
                UserName = db.Users
                    .Where(user => user.Id == entry.UserId)
                    .Select(user => user.FullName)
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (entry is null)
        {
            return null;
        }

        var details = entry.Details is null
            ? null
            : JsonSerializer.Deserialize<StatusDetails>(entry.Details, JsonSerializerOptions.Web);
        return new DeactivationResponse(details?.Reason, entry.UserName, entry.CreatedAt);
    }
}
