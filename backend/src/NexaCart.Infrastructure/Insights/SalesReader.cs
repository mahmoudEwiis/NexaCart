using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common;
using NexaCart.Application.Insights;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Domain.Returns;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Insights;

/// <summary>The one place that says what counts as revenue and as sold, so all pages show the same numbers.</summary>
internal sealed class SalesReader(ApplicationDbContext db)
{
    /// <summary>Returns every day, also those on which nothing happened.</summary>
    public async Task<IReadOnlyList<DailySales>> GetDaysAsync(
        DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var start = EgyptTime.StartOf(from);
        var end = EgyptTime.StartOf(to.AddDays(1));

        // The database counts by the hour, because its idea of summer time in Egypt may be an old one.
        var paid = await db.Payments
            .Where(payment => payment.Status == PaymentStatus.Paid && payment.PaidAt >= start && payment.PaidAt < end)
            .GroupBy(payment => EF.Functions.DateDiffHour(start, payment.PaidAt!.Value))
            .Select(hour => new { Hour = hour.Key, Amount = hour.Sum(payment => payment.Amount) })
            .ToListAsync(cancellationToken);
        var refunded = await db.Refunds
            .Where(refund => refund.Status != RefundStatus.Failed
                && refund.CreatedAt >= start && refund.CreatedAt < end)
            .GroupBy(refund => EF.Functions.DateDiffHour(start, refund.CreatedAt))
            .Select(hour => new { Hour = hour.Key, Amount = hour.Sum(refund => refund.Amount) })
            .ToListAsync(cancellationToken);
        var orders = await db.Orders
            .Where(order => order.CreatedAt >= start && order.CreatedAt < end)
            .GroupBy(order => EF.Functions.DateDiffHour(start, order.CreatedAt))
            .Select(hour => new { Hour = hour.Key, Count = hour.Count() })
            .ToListAsync(cancellationToken);

        var paidByDay = paid.ToLookup(hour => DayOf(hour.Hour), hour => hour.Amount);
        var refundedByDay = refunded.ToLookup(hour => DayOf(hour.Hour), hour => hour.Amount);
        var ordersByDay = orders.ToLookup(hour => DayOf(hour.Hour), hour => hour.Count);
        return
        [
            .. Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).Select(day =>
                new DailySales(day, paidByDay[day].Sum(), refundedByDay[day].Sum(), ordersByDay[day].Sum()))
        ];

        DateOnly DayOf(int hour) => EgyptTime.DayOf(start.AddHours(hour));
    }

    /// <summary>Returns the products of which most pieces were sold, the best first.</summary>
    public async Task<IReadOnlyList<SoldProduct>> GetTopProductsAsync(
        DateOnly from, DateOnly to, int count, CancellationToken cancellationToken)
    {
        var start = EgyptTime.StartOf(from);
        var end = EgyptTime.StartOf(to.AddDays(1));
        var items = db.Orders
            .Where(order => order.CreatedAt >= start && order.CreatedAt < end
                && order.Status != OrderStatus.Cancelled
                && order.Status != OrderStatus.Returned
                && !(order.Status == OrderStatus.Pending && order.PaymentMethod == PaymentMethod.Online))
            .SelectMany(order => order.Items);
        var sold = items.Select(item => new { item.ProductVariantId, item.Quantity });
        var cameBack = db.ReturnRequests
            .Where(request => request.Status == ReturnStatus.Received)
            .SelectMany(request => request.Items)
            .Join(
                items,
                returned => returned.OrderItemId,
                item => item.Id,
                (returned, item) => new { item.ProductVariantId, Quantity = -returned.Quantity });

        var best = await sold.Concat(cameBack)
            .Join(
                db.ProductVariants,
                row => row.ProductVariantId,
                variant => variant.Id,
                (row, variant) => new { variant.ProductId, row.Quantity })
            .GroupBy(row => row.ProductId)
            .Select(rows => new { ProductId = rows.Key, Quantity = rows.Sum(row => row.Quantity) })
            .Where(row => row.Quantity > 0)
            .OrderByDescending(row => row.Quantity)
            .ThenBy(row => row.ProductId)
            .Take(count)
            .Join(
                db.Products,
                row => row.ProductId,
                product => product.Id,
                (row, product) => new { product.Id, product.Name, product.NameAr, row.Quantity })
            .ToListAsync(cancellationToken);

        return
        [
            .. best.OrderByDescending(row => row.Quantity).ThenBy(row => row.Id)
                .Select(row => new SoldProduct(new CatalogReference(row.Id, row.Name, row.NameAr), row.Quantity))
        ];
    }
}
