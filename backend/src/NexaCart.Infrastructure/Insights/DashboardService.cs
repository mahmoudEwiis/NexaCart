using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Application.Insights;
using NexaCart.Application.Orders;
using NexaCart.Application.Users;
using NexaCart.Domain.Orders;
using NexaCart.Infrastructure.Customers;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Insights;

internal sealed class DashboardService(
    ApplicationDbContext db, SalesReader sales, IOrderAdminService orders, TimeProvider clock) : IDashboardService
{
    private const int TopProductCount = 5;
    private const int RecentOrderCount = 5;

    public async Task<DashboardResponse> GetAsync(
        DashboardQuery query, IReadOnlyList<string> permissions, CancellationToken cancellationToken)
    {
        var period = Period.Last(query.Days, clock.GetUtcNow());
        var seesOrders = permissions.Contains(Permissions.OrdersRead);

        return new DashboardResponse(
            period.From,
            period.To,
            permissions.Contains(Permissions.SalesReportsRead)
                ? await GetSalesAsync(period, cancellationToken)
                : null,
            seesOrders ? await CountOrdersAsync(period, cancellationToken) : null,
            seesOrders
                ? (await orders.GetAllAsync(
                    new AdminOrdersQuery { PageSize = RecentOrderCount }, cancellationToken)).Items
                : null,
            permissions.Contains(Permissions.CustomersRead)
                ? await CountCustomersAsync(period, cancellationToken)
                : null,
            permissions.Contains(Permissions.ProductsRead)
                ? await db.Products.CountAsync(product => product.IsActive && product.IsPublished, cancellationToken)
                : null,
            permissions.Contains(Permissions.InventoryRead) ? await CountStockAsync(cancellationToken) : null,
            permissions.Contains(Permissions.ProductReportsRead)
                ? await GetTopProductsAsync(period, cancellationToken)
                : null);
    }

    private async Task<SalesFigures> GetSalesAsync(Period period, CancellationToken cancellationToken)
    {
        var count = period.DayCount;
        var days = await sales.GetDaysAsync(
            period with { From = period.From.AddDays(-count) }, cancellationToken);
        var shown = days.Skip(count).ToList();
        return new SalesFigures(
            shown.Sum(day => day.Revenue),
            shown.Sum(day => day.Paid),
            shown.Sum(day => day.Refunded),
            days.Take(count).Sum(day => day.Revenue),
            shown);
    }

    private async Task<OrderFigures> CountOrdersAsync(Period period, CancellationToken cancellationToken)
    {
        var counts = await sales.Placed(period)
            .GroupBy(order => order.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Status, group => group.Count, cancellationToken);

        return new OrderFigures(
            counts.Values.Sum(),
            counts.GetValueOrDefault(OrderStatus.Delivered),
            counts.GetValueOrDefault(OrderStatus.Cancelled),
            counts.GetValueOrDefault(OrderStatus.Returned),
            await db.Orders.CountAsync(order => order.Status == OrderStatus.Pending, cancellationToken));
    }

    private async Task<CustomerFigures> CountCustomersAsync(Period period, CancellationToken cancellationToken)
    {
        var start = period.Start;
        return new CustomerFigures(
            await db.Customers().CountAsync(cancellationToken),
            await db.Customers().CountAsync(user => user.CreatedAt >= start, cancellationToken));
    }

    private async Task<IReadOnlyList<SoldProduct>> GetTopProductsAsync(
        Period period, CancellationToken cancellationToken) =>
        await sales.Products(period)
            .Where(row => row.Quantity > 0)
            .Join(
                db.Products,
                row => row.ProductId,
                product => product.Id,
                (row, product) => new { product.Id, product.Name, product.NameAr, row.Quantity })
            .OrderByDescending(row => row.Quantity)
            .ThenBy(row => row.Id)
            .Take(TopProductCount)
            .Select(row => new SoldProduct(new CatalogReference(row.Id, row.Name, row.NameAr), row.Quantity))
            .ToListAsync(cancellationToken);

    /// <summary>The same variants as in the list of what is running low.</summary>
    private async Task<StockFigures> CountStockAsync(CancellationToken cancellationToken)
    {
        var low =
            from stock in db.Inventories
            join variant in db.ProductVariants on stock.ProductVariantId equals variant.Id
            join product in db.Products on variant.ProductId equals product.Id
            where product.IsActive && variant.IsActive
                && stock.OnHandQuantity - stock.ReservedQuantity <= stock.LowStockThreshold
            select stock.OnHandQuantity - stock.ReservedQuantity;

        var all = await low.CountAsync(cancellationToken);
        var empty = await low.CountAsync(available => available == 0, cancellationToken);
        return new StockFigures(all - empty, empty);
    }
}
