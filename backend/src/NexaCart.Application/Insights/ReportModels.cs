using FluentValidation;
using NexaCart.Application.Common.Exceptions;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.Application.Insights;

/// <summary>What a report is about. The names are parts of addresses.</summary>
public enum ReportType
{
    /// <summary>The money and the number of orders of every day.</summary>
    Sales,

    /// <summary>Every order that was placed.</summary>
    Orders,

    /// <summary>What was sold of every product.</summary>
    Products,

    /// <summary>Who ordered, and what they paid.</summary>
    Customers,

    /// <summary>What every coupon cost and brought.</summary>
    Coupons,

    /// <summary>The stock of every variant as it is now.</summary>
    Inventory
}

/// <summary>The last 30 days when no days are given. Days are those of Egypt. Files always have all rows.</summary>
public sealed record ReportQuery : PageRequest
{
    public DateOnly? From { get; init; }

    /// <summary>The last day, which is included.</summary>
    public DateOnly? To { get; init; }

    /// <summary>"en" or "ar", for the titles and the names.</summary>
    public string Language { get; init; } = Languages.English;
}

public sealed class ReportQueryValidator : PageRequestValidator<ReportQuery>
{
    /// <summary>A leap year.</summary>
    public const int MaxDays = 366;

    /// <summary>What fits on paper. Longer reports are for Excel.</summary>
    public const int MaxRows = 1000;

    private static readonly DateOnly _first = new(2000, 1, 1);
    private static readonly DateOnly _last = new(2100, 1, 1);

    public ReportQueryValidator()
        : base(MaxRows)
    {
        RuleFor(query => query.Language).SupportedLanguage();
        RuleFor(query => query.From).InclusiveBetween(_first, _last);
        RuleFor(query => query.To).InclusiveBetween(_first, _last);
        RuleFor(query => query.To).NotNull().When(query => query.From is not null);
        RuleFor(query => query.From).NotNull().When(query => query.To is not null);
        RuleFor(query => query.To)
            .GreaterThanOrEqualTo(query => query.From)
            .Must((query, to) => to!.Value.DayNumber - query.From!.Value.DayNumber < MaxDays)
            .WithErrorCode("period_too_long")
            .When(query => query.From is not null && query.To is not null);
    }
}

public enum ReportColumnType
{
    Text,

    /// <summary>Without a time.</summary>
    Day,

    Number,

    /// <summary>In Egyptian pounds.</summary>
    Money
}

public sealed record ReportColumn(string Title, ReportColumnType Type);

/// <param name="Title">What the report is called.</param>
/// <param name="From">The first day. Null when the report shows how it is now.</param>
/// <param name="To">The last day.</param>
/// <param name="Columns">What the cells of a row are.</param>
/// <param name="Rows">One cell for every column. A cell is null when there is nothing to say.</param>
/// <param name="Keys">
/// What the rows of this page are about: the ID of an order, a product, a customer or a coupon, or the day. Null when it
/// no longer exists.
/// </param>
/// <param name="Totals">Of all rows, not only of this page. Null for columns that can't be added up.</param>
/// <param name="Sales">Only in the report about sales.</param>
public sealed record ReportResponse(
    string Title,
    DateOnly? From,
    DateOnly? To,
    IReadOnlyList<ReportColumn> Columns,
    PagedResult<IReadOnlyList<object?>> Rows,
    IReadOnlyList<string?> Keys,
    IReadOnlyList<object?> Totals,
    SalesComparison? Sales);

/// <param name="Current">The days of the report.</param>
/// <param name="Previous">As many days just before.</param>
/// <param name="Days">Every day of the report, the oldest first.</param>
public sealed record SalesComparison(PeriodSales Current, PeriodSales Previous, IReadOnlyList<DailySales> Days);

/// <summary>The same numbers as on the dashboard.</summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day.</param>
/// <param name="Revenue">What arrived, less what went back. Can be negative.</param>
/// <param name="Refunded">What went back, or is on its way.</param>
/// <param name="RefundedOrders">How many orders that money belongs to.</param>
/// <param name="Orders">How many were placed, also those that were cancelled later.</param>
/// <param name="AverageOrder">
/// What an order costs, without cancelled, refused and unpaid online orders. Null when there are none.
/// </param>
public sealed record PeriodSales(
    DateOnly From,
    DateOnly To,
    decimal Revenue,
    decimal Refunded,
    int RefundedOrders,
    int Orders,
    decimal? AverageOrder);

public sealed record ReportFile(string Name, byte[] Content)
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
}

public static class ReportPermissions
{
    /// <summary>An employee needs all of them.</summary>
    public static IReadOnlyList<string> Of(ReportType type) => type switch
    {
        ReportType.Products => [Permissions.ProductReportsRead],
        ReportType.Inventory => [Permissions.InventoryReportsRead],
        // It has names and emails.
        ReportType.Customers => [Permissions.SalesReportsRead, Permissions.CustomersRead],
        _ => [Permissions.SalesReportsRead]
    };
}

public static class ReportErrors
{
    public static ForbiddenException NotAllowed() => new("forbidden", "This needs a permission that you don't have");
}
