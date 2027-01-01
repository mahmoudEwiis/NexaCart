using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Application.Inventory;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Inventory;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Inventory;

internal sealed class InventoryService(
    ApplicationDbContext db, StockLedger ledger, ImageStore images, TimeProvider clock) : IInventoryService
{
    public Task<PagedResult<InventoryItemResponse>> GetAllAsync(
        InventoryQuery query, CancellationToken cancellationToken)
    {
        var rows = Rows();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            rows = rows.Where(row =>
                row.Product.Name.Contains(search)
                || row.Product.NameAr!.Contains(search)
                || row.Variant.Sku.Contains(search));
        }

        if (query.ProductId is not null)
        {
            rows = rows.Where(row => row.Product.Id == query.ProductId);
        }

        rows = query.Status switch
        {
            StockStatus.InStock => rows.Where(row => row.Available > row.Stock.LowStockThreshold),
            StockStatus.LowStock => rows.Where(row =>
                row.Available > 0 && row.Available <= row.Stock.LowStockThreshold),
            StockStatus.OutOfStock => rows.Where(row => row.Available == 0),
            _ => rows
        };

        return ReadPageAsync(
            rows,
            rows.OrderByDescending(row => row.Product.CreatedAt)
                .ThenBy(row => row.Product.Id)
                .ThenBy(row => row.Variant.DisplayOrder)
                .ThenBy(row => row.Variant.Id),
            query,
            cancellationToken);
    }

    public Task<PagedResult<InventoryItemResponse>> GetLowStockAsync(
        LowStockQuery query, CancellationToken cancellationToken)
    {
        var rows = Rows().Where(row => row.Product.IsActive
            && row.Variant.IsActive
            && row.Available <= row.Stock.LowStockThreshold);

        return ReadPageAsync(
            rows, rows.OrderBy(row => row.Available).ThenBy(row => row.Variant.Sku), query, cancellationToken);
    }

    public async Task<PagedResult<InventoryTransactionResponse>> GetTransactionsAsync(
        InventoryTransactionQuery query, CancellationToken cancellationToken)
    {
        var transactions = db.InventoryTransactions.AsNoTracking();

        if (query.VariantId is not null)
        {
            transactions = transactions.Where(transaction => transaction.ProductVariantId == query.VariantId);
        }

        if (query.ProductId is not null)
        {
            transactions = transactions.Where(transaction => db.ProductVariants.Any(variant =>
                variant.Id == transaction.ProductVariantId && variant.ProductId == query.ProductId));
        }

        if (query.Type is not null)
        {
            transactions = transactions.Where(transaction => transaction.Type == query.Type);
        }

        if (query.Kind is { } kind)
        {
            var types = StockChangeKinds.TypesOf(kind);
            transactions = transactions.Where(transaction => types.Contains(transaction.Type));
        }

        if (query.OrderId is not null)
        {
            transactions = transactions.Where(transaction =>
                transaction.ReferenceType == InventoryReferenceType.Order && transaction.ReferenceId == query.OrderId);
        }

        if (query.FromDate is not null)
        {
            transactions = transactions.Where(transaction => transaction.CreatedAt >= query.FromDate);
        }

        if (query.ToDate is not null)
        {
            transactions = transactions.Where(transaction => transaction.CreatedAt < query.ToDate);
        }

        var totalCount = await transactions.CountAsync(cancellationToken);
        var page = await transactions
            .OrderByDescending(transaction => transaction.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Join(
                db.ProductVariants,
                transaction => transaction.ProductVariantId,
                variant => variant.Id,
                (transaction, variant) => new { Transaction = transaction, Variant = variant })
            .Join(
                db.Products,
                row => row.Variant.ProductId,
                product => product.Id,
                (row, product) => new
                {
                    row.Transaction,
                    row.Variant.Sku,
                    Product = new CatalogReference(product.Id, product.Name, product.NameAr),
                    OrderNumber = db.Orders
                        .Where(order => order.Id == row.Transaction.ReferenceId)
                        .Select(order => order.Number)
                        .FirstOrDefault(),
                    UserName = db.Users
                        .Where(user => user.Id == row.Transaction.CreatedByUserId)
                        .Select(user => user.FullName)
                        .FirstOrDefault()
                })
            .OrderByDescending(row => row.Transaction.Id)
            .ToListAsync(cancellationToken);

        return new PagedResult<InventoryTransactionResponse>(
            [.. page.Select(row => ToResponse(row.Transaction, row.Sku, row.Product, row.OrderNumber, row.UserName))],
            query.Page,
            query.PageSize,
            totalCount);
    }

    public async Task<StockActivityResponse> GetActivityAsync(Guid productId, CancellationToken cancellationToken)
    {
        var today = EgyptTime.DayOf(clock.GetUtcNow());
        var from = today.AddDays(1 - InventoryRules.ActivityDays);
        var start = EgyptTime.StartOf(from);
        var reservations = StockChangeKinds.TypesOf(StockChangeKind.Reserved);

        var transactions = await db.InventoryTransactions
            .Where(transaction => transaction.CreatedAt >= start
                && !reservations.Contains(transaction.Type)
                && db.ProductVariants.Any(variant =>
                    variant.Id == transaction.ProductVariantId && variant.ProductId == productId))
            .Select(transaction => new
            {
                VariantId = transaction.ProductVariantId,
                transaction.CreatedAt,
                transaction.Type,
                transaction.Quantity
            })
            .ToListAsync(cancellationToken);

        // The database doesn't know when a day starts in Egypt.
        var changes = transactions
            .Select(row => new
            {
                row.VariantId,
                Day = EgyptTime.DayOf(row.CreatedAt),
                Change = StockChange.Of(row.Type, row.Quantity).OnHand,
                IsShipped = row.Type == InventoryTransactionType.OrderDeduction
            })
            .GroupBy(row => new { row.VariantId, row.Day })
            .Select(group => new StockDayResponse(
                group.Key.VariantId,
                group.Key.Day,
                group.Sum(row => Math.Max(row.Change, 0)),
                group.Sum(row => Math.Max(-row.Change, 0)),
                group.Sum(row => row.IsShipped ? -row.Change : 0)))
            .OrderBy(day => day.Day)
            .ThenBy(day => day.VariantId);
        return new StockActivityResponse(from, today, [.. changes]);
    }

    public async Task<InventoryItemResponse> AdjustAsync(
        StockAdjustmentRequest request, CancellationToken cancellationToken)
    {
        await db.InTransactionAsync(async ct =>
        {
            var moved = await ledger.TryMoveAsync(
                request.VariantId, request.Type!.Value, request.Quantity, ct, reason: request.Reason.TrimToNull());
            if (!moved)
            {
                var sku = await db.ProductVariants
                    .Where(variant => variant.Id == request.VariantId)
                    .Select(variant => variant.Sku)
                    .SingleOrDefaultAsync(ct)
                    ?? throw InventoryErrors.UnknownVariant();
                throw InventoryErrors.InsufficientStock([sku]);
            }

            return await db.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetAsync(request.VariantId, cancellationToken);
    }

    public async Task<InventoryItemResponse> SetLowStockThresholdAsync(
        Guid variantId, LowStockThresholdRequest request, CancellationToken cancellationToken)
    {
        // Leaves the quantities alone, so it can't undo a sale at the same moment.
        await db.Inventories
            .Where(stock => stock.ProductVariantId == variantId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(stock => stock.LowStockThreshold, request.Threshold!.Value), cancellationToken);
        return await GetAsync(variantId, cancellationToken);
    }

    private IQueryable<StockRow> Rows() =>
        from stock in db.Inventories.AsNoTracking()
        join variant in db.ProductVariants on stock.ProductVariantId equals variant.Id
        join product in db.Products on variant.ProductId equals product.Id
        select new StockRow
        {
            Stock = stock,
            Variant = variant,
            Product = product,
            Available = stock.OnHandQuantity - stock.ReservedQuantity
        };

    private async Task<InventoryItemResponse> GetAsync(Guid variantId, CancellationToken cancellationToken) =>
        await ToResponses(Rows().Where(row => row.Variant.Id == variantId)).SingleOrDefaultAsync(cancellationToken)
            ?? throw InventoryErrors.VariantNotFound();

    private async Task<PagedResult<InventoryItemResponse>> ReadPageAsync(
        IQueryable<StockRow> rows,
        IOrderedQueryable<StockRow> ordered,
        PageRequest query,
        CancellationToken cancellationToken)
    {
        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await ToResponses(ordered.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<InventoryItemResponse>(page, query.Page, query.PageSize, totalCount);
    }

    private IQueryable<InventoryItemResponse> ToResponses(IQueryable<StockRow> rows)
    {
        var baseUrl = images.BaseUrl;
        return rows.Select(row => new InventoryItemResponse(
            row.Variant.Id,
            row.Variant.Sku,
            new CatalogReference(row.Product.Id, row.Product.Name, row.Product.NameAr),
            ImageResponse.From(
                baseUrl,
                row.Product.Images.Where(image => image.IsPrimary).Select(image => image.ImageKey).FirstOrDefault()),
            row.Variant.AttributeValues
                .Join(
                    db.ProductAttributes,
                    value => value.AttributeId,
                    attribute => attribute.Id,
                    (value, attribute) => new { value, attribute })
                .OrderBy(pair => pair.attribute.Name)
                .Select(pair => new VariantAttributeResponse(
                    pair.attribute.Id,
                    pair.attribute.Name,
                    pair.attribute.NameAr,
                    pair.value.Value,
                    pair.value.ValueAr))
                .ToList(),
            row.Product.IsActive && row.Variant.IsActive,
            row.Stock.OnHandQuantity,
            row.Stock.ReservedQuantity,
            row.Available,
            row.Stock.LowStockThreshold,
            StockLevel.Of(row.Available, row.Stock.LowStockThreshold),
            row.Stock.UpdatedAt));
    }

    private static InventoryTransactionResponse ToResponse(
        InventoryTransaction transaction, string sku, CatalogReference product, string? orderNumber, string? userName)
    {
        var change = StockChange.Of(transaction.Type, transaction.Quantity);
        return new InventoryTransactionResponse(
            transaction.Id,
            transaction.ProductVariantId,
            sku,
            product,
            transaction.Type,
            transaction.Quantity,
            change.OnHand,
            change.Reserved,
            transaction.OnHandAfter,
            transaction.ReservedAfter,
            transaction.ReferenceId,
            orderNumber,
            transaction.Reason,
            transaction.CreatedByUserId,
            userName,
            transaction.CreatedAt);
    }

    private sealed class StockRow
    {
        public required InventoryItem Stock { get; init; }
        public required ProductVariant Variant { get; init; }
        public required Product Product { get; init; }
        public required int Available { get; init; }
    }
}
