using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Common;
using NexaCart.Application.Insights;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Domain.Returns;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Insights;

/// <summary>Full days in Egypt.</summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day, which is included.</param>
internal sealed record Period(DateOnly From, DateOnly To)
{
    public DateTimeOffset Start => EgyptTime.StartOf(From);

    /// <summary>The first moment that doesn't belong to it.</summary>
    public DateTimeOffset End => EgyptTime.StartOf(To.AddDays(1));

    public int DayCount => To.DayNumber - From.DayNumber + 1;

    /// <summary>As many days just before.</summary>
    public Period Previous => new(From.AddDays(-DayCount), From.AddDays(-1));

    /// <summary>The last days until today, which is included.</summary>
    public static Period Last(int days, DateTimeOffset now)
    {
        var today = EgyptTime.DayOf(now);
        return new Period(today.AddDays(1 - days), today);
    }
}

/// <summary>What customers bought of a product.</summary>
internal sealed class ProductSales
{
    public Guid ProductId { get; init; }

    /// <summary>The pieces that they kept.</summary>
    public int Quantity { get; init; }

    /// <summary>The pieces that came back.</summary>
    public int Returned { get; init; }

    /// <summary>What the kept pieces cost them, with the discounts taken off.</summary>
    public decimal Amount { get; init; }
}

/// <summary>The one place that says what counts as revenue and as sold, so all pages show the same numbers.</summary>
internal sealed class SalesReader(ApplicationDbContext db)
{
    public IQueryable<Order> Placed(Period period)
    {
        var (start, end) = (period.Start, period.End);
        return db.Orders.Where(order => order.CreatedAt >= start && order.CreatedAt < end);
    }

    /// <summary>Placed, and neither cancelled, refused nor still waiting for an online payment.</summary>
    public IQueryable<Order> Sold(Period period) => Placed(period).Where(order =>
        order.Status != OrderStatus.Cancelled
        && order.Status != OrderStatus.Returned
        && !(order.Status == OrderStatus.Pending && order.PaymentMethod == PaymentMethod.Online));

    /// <summary>Money that arrived, whenever the order was placed.</summary>
    public IQueryable<Payment> Paid(Period period)
    {
        var (start, end) = (period.Start, period.End);
        return db.Payments.Where(payment =>
            payment.Status == PaymentStatus.Paid && payment.PaidAt >= start && payment.PaidAt < end);
    }

    /// <summary>Money that went back or is on its way, whenever it had arrived.</summary>
    public IQueryable<Refund> Refunded(Period period)
    {
        var (start, end) = (period.Start, period.End);
        return db.Refunds.Where(refund =>
            refund.Status != RefundStatus.Failed && refund.CreatedAt >= start && refund.CreatedAt < end);
    }

    /// <summary>Returns every day, also those on which nothing happened.</summary>
    public async Task<IReadOnlyList<DailySales>> GetDaysAsync(Period period, CancellationToken cancellationToken)
    {
        // The database counts by the hour, because its idea of summer time in Egypt may be an old one.
        var start = period.Start;
        var paid = await Paid(period)
            .GroupBy(payment => EF.Functions.DateDiffHour(start, payment.PaidAt!.Value))
            .Select(hour => new { Hour = hour.Key, Amount = hour.Sum(payment => payment.Amount) })
            .ToListAsync(cancellationToken);
        var refunded = await Refunded(period)
            .GroupBy(refund => EF.Functions.DateDiffHour(start, refund.CreatedAt))
            .Select(hour => new { Hour = hour.Key, Amount = hour.Sum(refund => refund.Amount) })
            .ToListAsync(cancellationToken);
        var orders = await Placed(period)
            .GroupBy(order => EF.Functions.DateDiffHour(start, order.CreatedAt))
            .Select(hour => new { Hour = hour.Key, Count = hour.Count() })
            .ToListAsync(cancellationToken);

        var paidByDay = paid.ToLookup(hour => DayOf(hour.Hour), hour => hour.Amount);
        var refundedByDay = refunded.ToLookup(hour => DayOf(hour.Hour), hour => hour.Amount);
        var ordersByDay = orders.ToLookup(hour => DayOf(hour.Hour), hour => hour.Count);
        return
        [
            .. Enumerable.Range(0, period.DayCount).Select(period.From.AddDays).Select(day =>
                new DailySales(day, paidByDay[day].Sum(), refundedByDay[day].Sum(), ordersByDay[day].Sum()))
        ];

        DateOnly DayOf(int hour) => EgyptTime.DayOf(start.AddHours(hour));
    }

    /// <summary>One for every product that was sold, also when all pieces came back.</summary>
    public IQueryable<ProductSales> Products(Period period)
    {
        var items = Sold(period).SelectMany(order => order.Items);
        var sold = items.Select(item => new
        {
            item.ProductVariantId,
            item.Quantity,
            Returned = 0,
            Amount = (item.UnitPrice * item.Quantity) - item.DiscountAmount
        });
        // The same amount as OrderItem.PaidFor.
        var cameBack = db.ReturnRequests
            .Where(request => request.Status == ReturnStatus.Received)
            .SelectMany(request => request.Items)
            .Join(
                items,
                returned => returned.OrderItemId,
                item => item.Id,
                (returned, item) => new
                {
                    item.ProductVariantId,
                    Quantity = -returned.Quantity,
                    Returned = returned.Quantity,
                    Amount = -Math.Round(
                        ((item.UnitPrice * item.Quantity) - item.DiscountAmount) * returned.Quantity / item.Quantity,
                        2)
                });

        return sold.Concat(cameBack)
            .Join(
                db.ProductVariants,
                row => row.ProductVariantId,
                variant => variant.Id,
                (row, variant) => new { variant.ProductId, row.Quantity, row.Returned, row.Amount })
            .GroupBy(row => row.ProductId)
            .Select(rows => new ProductSales
            {
                ProductId = rows.Key,
                Quantity = rows.Sum(row => row.Quantity),
                Returned = rows.Sum(row => row.Returned),
                Amount = rows.Sum(row => row.Amount)
            });
    }
}
