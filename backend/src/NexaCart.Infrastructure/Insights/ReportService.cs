using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Insights;
using NexaCart.Application.Users;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Insights;

internal sealed class ReportService(ApplicationDbContext db, SalesReader sales, IAuditLog audit, TimeProvider clock)
    : IReportService
{
    private const int DefaultDays = 30;

    public async Task<ReportResponse> GetAsync(
        ReportType type, ReportQuery query, IReadOnlyList<string> permissions, CancellationToken cancellationToken)
    {
        var table = await ReadAsync(type, query, permissions, cancellationToken);
        return new ReportResponse(
            table.Title,
            table.Period?.From,
            table.Period?.To,
            table.Columns,
            new PagedResult<IReadOnlyList<object?>>(
                [.. table.Rows.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)],
                query.Page,
                query.PageSize,
                table.Rows.Count),
            [.. table.Keys.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)],
            table.GetTotals(),
            table is { Days: { } days, Period: { } period }
                ? await CompareAsync(period, days, cancellationToken)
                : null);
    }

    private async Task<SalesComparison> CompareAsync(
        Period period, IReadOnlyList<DailySales> days, CancellationToken cancellationToken)
    {
        var before = period.Previous;
        return new SalesComparison(
            await SumAsync(period, days, cancellationToken),
            await SumAsync(before, await sales.GetDaysAsync(before, cancellationToken), cancellationToken),
            days);
    }

    private async Task<PeriodSales> SumAsync(
        Period period, IReadOnlyList<DailySales> days, CancellationToken cancellationToken)
    {
        var refundedOrders = await sales.Refunded(period)
            .Join(db.Payments, refund => refund.PaymentId, payment => payment.Id, (_, payment) => payment.OrderId)
            .Distinct()
            .CountAsync(cancellationToken);
        var average = await sales.Sold(period)
            .AverageAsync(order => (decimal?)order.GrandTotal, cancellationToken);
        return new PeriodSales(
            period.From,
            period.To,
            days.Sum(day => day.Revenue),
            days.Sum(day => day.Refunded),
            refundedOrders,
            days.Sum(day => day.Orders),
            average is { } amount ? Math.Round(amount, 2) : null);
    }

    public async Task<ReportFile> ExportAsync(
        ReportType type, ReportQuery query, IReadOnlyList<string> permissions, CancellationToken cancellationToken)
    {
        var table = await ReadAsync(type, query, permissions, cancellationToken);
        var (from, to) = table.Period ?? Period.Last(1, clock.GetUtcNow());
        var content = table.ToExcel();

        audit.Record(AuditActions.ReportExported, "Report", type, new { from, to, rows = table.Rows.Count });
        await db.SaveChangesAsync(cancellationToken);
        var days = from == to ? $"{to:yyyy-MM-dd}" : $"{from:yyyy-MM-dd}-{to:yyyy-MM-dd}";
        return new ReportFile(
            string.Create(CultureInfo.InvariantCulture, $"{type.ToString().ToLowerInvariant()}-{days}.xlsx"), content);
    }

    private Task<ReportTable> ReadAsync(
        ReportType type, ReportQuery query, IReadOnlyList<string> permissions, CancellationToken cancellationToken)
    {
        if (!ReportPermissions.Of(type).All(permissions.Contains))
        {
            throw ReportErrors.NotAllowed();
        }

        var period = query is { From: { } from, To: { } to }
            ? new Period(from, to)
            : Period.Last(DefaultDays, clock.GetUtcNow());
        var arabic = query.Language == Languages.Arabic;
        return type switch
        {
            ReportType.Sales => ReadSalesAsync(period, arabic, cancellationToken),
            ReportType.Orders => ReadOrdersAsync(period, arabic, cancellationToken),
            ReportType.Products => ReadProductsAsync(period, arabic, cancellationToken),
            ReportType.Customers => ReadCustomersAsync(period, arabic, cancellationToken),
            ReportType.Coupons => ReadCouponsAsync(period, arabic, cancellationToken),
            _ => ReadInventoryAsync(arabic, cancellationToken)
        };
    }

    private async Task<ReportTable> ReadSalesAsync(Period period, bool arabic, CancellationToken cancellationToken)
    {
        var days = await sales.GetDaysAsync(period, cancellationToken);
        return new ReportTable(arabic, arabic ? "المبيعات" : "Sales", period) { Days = days }
            .Day("Day", "اليوم")
            .Number("Orders placed", "طلبات جديدة")
            .Money("Paid", "المدفوع")
            .Money("Refunded", "المبالغ المردودة")
            .Money("Revenue", "الإيراد")
            .Fill(
                [.. days.Reverse()],
                day => day.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                day => [day.Day, day.Orders, day.Paid, day.Refunded, day.Revenue]);
    }

    private async Task<ReportTable> ReadOrdersAsync(Period period, bool arabic, CancellationToken cancellationToken)
    {
        var orders = await sales.Placed(period)
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Id)
            .Select(order => new
            {
                order.Id,
                order.Number,
                order.CreatedAt,
                order.Status,
                order.PaymentMethod,
                Governorate = arabic ? order.Address.GovernorateNameAr : order.Address.GovernorateName,
                order.Subtotal,
                order.DiscountTotal,
                order.ShippingFee,
                order.TaxTotal,
                order.GrandTotal,
                Paid = db.Payments
                    .Where(payment => payment.OrderId == order.Id && payment.Status == PaymentStatus.Paid)
                    .Sum(payment => payment.Amount),
                Refunded = db.Payments
                    .Where(payment => payment.OrderId == order.Id && payment.Status == PaymentStatus.Paid)
                    .Sum(payment => payment.RefundedAmount)
            })
            .ToListAsync(cancellationToken);

        return new ReportTable(arabic, arabic ? "الطلبات" : "Orders", period)
            .Text("Order", "الطلب")
            .Day("Day", "اليوم")
            .Text("Status", "الحالة")
            .Text("Payment", "الدفع")
            .Text("Governorate", "المحافظة")
            .Money("Products", "المنتجات")
            .Money("Discount", "الخصم")
            .Money("Delivery", "التوصيل")
            .Money("Total", "الإجمالي")
            .Money("Tax in the total", "الضريبة ضمن الإجمالي")
            .Money("Paid until now", "المدفوع حتى الآن")
            .Money("Refunded until now", "المردود حتى الآن")
            .Fill(orders, order => order.Id, order =>
            [
                order.Number,
                EgyptTime.DayOf(order.CreatedAt),
                NameOf(order.Status, arabic),
                NameOf(order.PaymentMethod, arabic),
                order.Governorate,
                order.Subtotal,
                order.DiscountTotal,
                order.ShippingFee,
                order.GrandTotal,
                order.TaxTotal,
                order.Paid,
                order.Refunded
            ]);
    }

    private async Task<ReportTable> ReadProductsAsync(Period period, bool arabic, CancellationToken cancellationToken)
    {
        var products = await sales.Products(period)
            .Join(
                db.Products,
                row => row.ProductId,
                product => product.Id,
                (row, product) => new
                {
                    product.Id,
                    product.Name,
                    product.NameAr,
                    row.Quantity,
                    row.Returned,
                    row.Amount
                })
            .OrderByDescending(row => row.Quantity)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

        return new ReportTable(arabic, arabic ? "المنتجات" : "Products", period)
            .Text("Product", "المنتج")
            .Number("Sold", "المباع")
            .Number("Came back", "المرتجع")
            .Money("Amount", "القيمة")
            .Fill(products, row => row.Id, row =>
            [
                In(arabic, row.Name, row.NameAr), row.Quantity, row.Returned, row.Amount
            ]);
    }

    private async Task<ReportTable> ReadCustomersAsync(Period period, bool arabic, CancellationToken cancellationToken)
    {
        var placed = sales.Placed(period);
        var paid =
            from payment in sales.Paid(period)
            join order in db.Orders on payment.OrderId equals order.Id
            select new { order.UserId, payment.Amount };
        var refunded =
            from refund in sales.Refunded(period)
            join payment in db.Payments on refund.PaymentId equals payment.Id
            join order in db.Orders on payment.OrderId equals order.Id
            select new { order.UserId, refund.Amount };

        var customers = await db.Users
            .Select(user => new
            {
                user.Id,
                user.FullName,
                user.Email,
                Placed = placed.Count(order => order.UserId == user.Id),
                Completed = placed.Count(
                    order => order.UserId == user.Id && order.Status == OrderStatus.Delivered),
                Paid = paid.Where(row => row.UserId == user.Id).Sum(row => row.Amount),
                Refunded = refunded.Where(row => row.UserId == user.Id).Sum(row => row.Amount)
            })
            .Where(row => row.Placed > 0 || row.Paid > 0 || row.Refunded > 0)
            .OrderByDescending(row => row.Paid - row.Refunded)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

        return new ReportTable(arabic, arabic ? "العملاء" : "Customers", period)
            .Text("Customer", "العميل")
            .Text("Email", "البريد الإلكتروني")
            .Number("Orders placed", "طلبات جديدة")
            .Number("Delivered", "تم التسليم")
            .Money("Paid", "المدفوع")
            .Money("Refunded", "المبالغ المردودة")
            .Money("Revenue", "الإيراد")
            .Fill(customers, row => row.Id, row =>
            [
                row.FullName, row.Email, row.Placed, row.Completed, row.Paid, row.Refunded, row.Paid - row.Refunded
            ]);
    }

    private async Task<ReportTable> ReadCouponsAsync(Period period, bool arabic, CancellationToken cancellationToken)
    {
        var coupons = await sales.Sold(period)
            .Where(order => order.CouponCode != null)
            .GroupBy(order => order.CouponCode)
            .Select(orders => new
            {
                Code = orders.Key,
                Id = db.Coupons
                    .Where(coupon => coupon.Code == orders.Key)
                    .Select(coupon => (Guid?)coupon.Id)
                    .FirstOrDefault(),
                Count = orders.Count(),
                Discount = orders.Sum(order => order.DiscountTotal),
                Total = orders.Sum(order => order.GrandTotal)
            })
            .OrderByDescending(row => row.Count)
            .ThenBy(row => row.Code)
            .ToListAsync(cancellationToken);

        return new ReportTable(arabic, arabic ? "الكوبونات" : "Coupons", period)
            .Text("Coupon", "الكوبون")
            .Number("Orders", "الطلبات")
            .Money("Discount", "الخصم")
            .Money("Total of the orders", "إجمالي الطلبات")
            .Fill(coupons, row => row.Id, row => [row.Code, row.Count, row.Discount, row.Total]);
    }

    private async Task<ReportTable> ReadInventoryAsync(bool arabic, CancellationToken cancellationToken)
    {
        var rows = await (
                from stock in db.Inventories
                join variant in db.ProductVariants on stock.ProductVariantId equals variant.Id
                join product in db.Products on variant.ProductId equals product.Id
                orderby product.Name, product.Id, variant.DisplayOrder, variant.Id
                select new
                {
                    product.Id,
                    product.Name,
                    product.NameAr,
                    Values = variant.AttributeValues
                        .OrderBy(value => db.ProductAttributes
                            .Where(attribute => attribute.Id == value.AttributeId)
                            .Select(attribute => attribute.Name)
                            .First())
                        .Select(value => new { value.Value, value.ValueAr })
                        .ToList(),
                    variant.Sku,
                    stock.OnHandQuantity,
                    stock.ReservedQuantity,
                    variant.Price
                })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        return new ReportTable(arabic, arabic ? "المخزون" : "Inventory", period: null)
            .Text("Product", "المنتج")
            .Text("Variant", "النوع")
            .Text("SKU", "SKU")
            .Number("In the store", "الموجود")
            .Number("Reserved", "المحجوز")
            .Number("Available", "المتاح")
            .Money("Price", "السعر", hasTotal: false)
            .Money("Value at this price", "القيمة بهذا السعر")
            .Fill(rows, row => row.Id, row =>
            [
                In(arabic, row.Name, row.NameAr),
                row.Values.Count == 0
                    ? null
                    : string.Join(" / ", row.Values.Select(value => In(arabic, value.Value, value.ValueAr))),
                row.Sku,
                row.OnHandQuantity,
                row.ReservedQuantity,
                row.OnHandQuantity - row.ReservedQuantity,
                row.Price,
                row.OnHandQuantity * row.Price
            ]);
    }

    /// <summary>The English text until somebody translates it.</summary>
    private static string In(bool arabic, string english, string? inArabic) =>
        arabic && !string.IsNullOrEmpty(inArabic) ? inArabic : english;

    /// <summary>The same words as in the web application.</summary>
    private static string NameOf(OrderStatus status, bool arabic) => status switch
    {
        OrderStatus.Pending => arabic ? "في انتظار التأكيد" : "Waiting for confirmation",
        OrderStatus.Confirmed => arabic ? "تم التأكيد" : "Confirmed",
        OrderStatus.Processing => arabic ? "قيد التجهيز" : "Being prepared",
        OrderStatus.Shipped => arabic ? "في الطريق" : "On its way",
        OrderStatus.Delivered => arabic ? "تم التسليم" : "Delivered",
        OrderStatus.Cancelled => arabic ? "ملغي" : "Cancelled",
        OrderStatus.Returned => arabic ? "مرتجع" : "Returned",
        _ => status.ToString()
    };

    private static string NameOf(PaymentMethod method, bool arabic) => method switch
    {
        PaymentMethod.CashOnDelivery => arabic ? "عند الاستلام" : "Cash on delivery",
        PaymentMethod.Online => arabic ? "أونلاين" : "Online",
        _ => method.ToString()
    };
}
