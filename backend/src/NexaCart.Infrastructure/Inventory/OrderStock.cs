using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Inventory;
using NexaCart.Domain.Inventory;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Inventory;

/// <summary>The transactions themselves say what an order still holds, so there is nothing else to keep in step.</summary>
internal sealed class OrderStock(ApplicationDbContext db, StockLedger ledger) : IOrderStock
{
    public async Task ReserveAsync(
        Guid orderId, IReadOnlyCollection<OrderStockItem> items, CancellationToken cancellationToken)
    {
        var held = await LockAsync(orderId, cancellationToken);
        if (held.Exists(item => item.Deducted > 0))
        {
            throw InventoryErrors.StockAlreadyDeducted();
        }

        if (held.Exists(item => item.Reserved > 0))
        {
            return;
        }

        var wanted = items
            .GroupBy(item => item.ProductVariantId)
            .Select(same => (VariantId: same.Key, Quantity: same.Sum(item => item.Quantity)));
        await MoveAsync(orderId, InventoryTransactionType.OrderReservation, wanted, cancellationToken);
    }

    public async Task ReleaseAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var held = await LockAsync(orderId, cancellationToken);
        await MoveAsync(
            orderId,
            InventoryTransactionType.ReservationRelease,
            held.Select(item => (item.VariantId, item.Reserved)),
            cancellationToken);
    }

    public async Task DeductAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var held = await LockAsync(orderId, cancellationToken);
        if (held.TrueForAll(item => item.Reserved == 0 && item.Deducted == 0))
        {
            throw InventoryErrors.StockNotReserved();
        }

        await MoveAsync(
            orderId,
            InventoryTransactionType.OrderDeduction,
            held.Select(item => (item.VariantId, item.Reserved)),
            cancellationToken);
    }

    public async Task RestockAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var held = await LockAsync(orderId, cancellationToken);
        if (held.TrueForAll(item => item.Deducted == 0))
        {
            throw InventoryErrors.StockNotDeducted();
        }

        await MoveAsync(
            orderId,
            InventoryTransactionType.ReturnRestock,
            held.Select(item => (item.VariantId, item.Deducted - item.Returned)),
            cancellationToken);
    }

    public async Task RestockItemsAsync(
        Guid orderId, IReadOnlyCollection<OrderStockItem> items, CancellationToken cancellationToken)
    {
        var held = await LockAsync(orderId, cancellationToken);
        var returned = items
            .GroupBy(item => item.ProductVariantId)
            .Select(same => (VariantId: same.Key, Quantity: same.Sum(item => item.Quantity)))
            .ToList();
        if (returned.Exists(item => item.Quantity > held
            .Where(stock => stock.VariantId == item.VariantId)
            .Sum(stock => stock.Deducted - stock.Returned)))
        {
            throw InventoryErrors.StockNotDeducted();
        }

        await MoveAsync(orderId, InventoryTransactionType.ReturnRestock, returned, cancellationToken);
    }

    /// <summary>
    /// Makes other calls for the same order wait until this transaction ends, then reads what the order holds. Without
    /// the lock, two cancellations at the same moment would both release it.
    /// </summary>
    private async Task<List<HeldStock>> LockAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await db.LockAsync($"order-stock-{orderId}", cancellationToken);

        var totals = await db.InventoryTransactions
            .Where(transaction => transaction.ReferenceType == InventoryReferenceType.Order
                && transaction.ReferenceId == orderId)
            .GroupBy(transaction => new { transaction.ProductVariantId, transaction.Type })
            .Select(same => new
            {
                same.Key.ProductVariantId,
                same.Key.Type,
                Quantity = same.Sum(transaction => transaction.Quantity)
            })
            .ToListAsync(cancellationToken);

        return
        [
            .. totals.GroupBy(total => total.ProductVariantId).Select(same =>
            {
                int Total(InventoryTransactionType type) =>
                    same.Where(total => total.Type == type).Sum(total => total.Quantity);

                var deducted = Total(InventoryTransactionType.OrderDeduction);
                return new HeldStock(
                    same.Key,
                    Total(InventoryTransactionType.OrderReservation)
                        - Total(InventoryTransactionType.ReservationRelease)
                        - deducted,
                    deducted,
                    Total(InventoryTransactionType.ReturnRestock));
            })
        ];
    }

    private async Task MoveAsync(
        Guid orderId,
        InventoryTransactionType type,
        IEnumerable<(Guid VariantId, int Quantity)> items,
        CancellationToken cancellationToken)
    {
        List<Guid> missing = [];
        foreach (var (variantId, quantity) in items.Where(item => item.Quantity != 0).OrderBy(item => item.VariantId))
        {
            if (!await ledger.TryMoveAsync(variantId, type, quantity, cancellationToken, orderId))
            {
                missing.Add(variantId);
            }
        }

        if (missing.Count > 0)
        {
            // Names all of them, so the customer can fix the cart in one go. The caller's transaction rolls back.
            throw InventoryErrors.InsufficientStock(await db.ProductVariants
                .Where(variant => missing.Contains(variant.Id))
                .OrderBy(variant => variant.Sku)
                .Select(variant => variant.Sku)
                .ToListAsync(cancellationToken));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>What an order did to the stock of one variant.</summary>
    private sealed record HeldStock(Guid VariantId, int Reserved, int Deducted, int Returned);
}
