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

    /// <summary>
    /// Makes other transactions that lock the same name wait until this one ends. Also works for what doesn't exist
    /// yet, where there is no row to lock.
    /// </summary>
    public static async Task LockAsync(
        this ApplicationDbContext db, string name, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException($"'{name}' can only be locked inside a database transaction.");
        }

        await db.Database.ExecuteSqlAsync($"""
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = {name}, @LockMode = 'Exclusive', @LockOwner = 'Transaction';
            IF @result < 0 THROW 50000, 'The lock was not granted.', 1;
            """, cancellationToken);
    }
}
