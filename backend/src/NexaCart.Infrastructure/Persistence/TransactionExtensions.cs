using Microsoft.EntityFrameworkCore;

namespace NexaCart.Infrastructure.Persistence;

internal static class TransactionExtensions
{
    /// <summary>
    /// Commits everything the action saved, or nothing when it throws. The action runs again after a lost
    /// connection, so it has to load the entities it changes itself.
    /// </summary>
    public static Task<T> InTransactionAsync<T>(
        this ApplicationDbContext db, Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            // Drop what a failed attempt added, so a retry starts clean.
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var result = await action(ct);
            await transaction.CommitAsync(ct);
            return result;
        }, cancellationToken);
}
