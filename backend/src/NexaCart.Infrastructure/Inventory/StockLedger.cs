using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Domain.Inventory;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Inventory;

/// <summary>The only code that changes the quantities, so that every change leaves a transaction behind.</summary>
internal sealed class StockLedger(ApplicationDbContext db, ICurrentUser currentUser, TimeProvider clock)
{
    /// <summary>
    /// Changes a stock and adds the transaction, which the caller saves. Returns false, and changes nothing, when
    /// there isn't enough or the variant has no stock record. To change several variants, start with the lowest id:
    /// two requests that lock them in a different order would wait for each other forever.
    /// </summary>
    public async Task<bool> TryMoveAsync(
        Guid variantId,
        InventoryTransactionType type,
        int quantity,
        CancellationToken cancellationToken,
        Guid? orderId = null,
        string? reason = null)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Stock only changes inside a database transaction.");
        }

        var change = StockChange.Of(type, quantity);
        var now = clock.GetUtcNow();
        // Checks and changes in one statement, so no other request can take the stock in between.
        var result = await db.Database.SqlQuery<StockQuantities>($"""
            UPDATE Inventories
            SET    OnHandQuantity = OnHandQuantity + {change.OnHand},
                   ReservedQuantity = ReservedQuantity + {change.Reserved},
                   UpdatedAt = {now}
            OUTPUT inserted.OnHandQuantity AS OnHand, inserted.ReservedQuantity AS Reserved
            WHERE  ProductVariantId = {variantId}
              AND  OnHandQuantity + {change.OnHand} >= ReservedQuantity + {change.Reserved}
            """).ToListAsync(cancellationToken);
        if (result is not [var after])
        {
            return false;
        }

        db.InventoryTransactions.Add(new InventoryTransaction
        {
            ProductVariantId = variantId,
            Type = type,
            Quantity = quantity,
            OnHandAfter = after.OnHand,
            ReservedAfter = after.Reserved,
            ReferenceType = orderId is null ? null : InventoryReferenceType.Order,
            ReferenceId = orderId,
            Reason = reason,
            CreatedByUserId = currentUser.OptionalId,
            CreatedAt = now
        });
        return true;
    }

    private sealed record StockQuantities(int OnHand, int Reserved);
}
