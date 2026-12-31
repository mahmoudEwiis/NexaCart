using FluentValidation;
using NexaCart.Application.Catalog;
using NexaCart.Application.Orders;

namespace NexaCart.Application.Insights;

/// <summary>The last days, today included.</summary>
public sealed record DashboardQuery
{
    /// <summary>7, 30 or 90.</summary>
    public int Days { get; init; } = 30;
}

public sealed class DashboardQueryValidator : AbstractValidator<DashboardQuery>
{
    private static readonly int[] _choices = [7, 30, 90];

    public DashboardQueryValidator() =>
        RuleFor(query => query.Days).Must(_choices.Contains).WithErrorCode("unknown_period");
}

/// <summary>
/// How the store is doing. A part is null when the employee may not see it. Days are those of Egypt, and amounts are
/// in Egyptian pounds.
/// </summary>
/// <param name="From">The first day.</param>
/// <param name="To">The last day, which is today.</param>
/// <param name="Sales">Needs reports.sales.</param>
/// <param name="Orders">Needs orders.read.</param>
/// <param name="RecentOrders">The newest ones of any time. Needs orders.read.</param>
/// <param name="Customers">Needs customers.read.</param>
/// <param name="ActiveProducts">Products that are active and published now. Needs products.read.</param>
/// <param name="Stock">Needs inventory.read.</param>
/// <param name="TopProducts">What was sold most often, the best first. Needs reports.products.</param>
public sealed record DashboardResponse(
    DateOnly From,
    DateOnly To,
    SalesFigures? Sales,
    OrderFigures? Orders,
    IReadOnlyList<AdminOrderSummary>? RecentOrders,
    CustomerFigures? Customers,
    int? ActiveProducts,
    StockFigures? Stock,
    IReadOnlyList<SoldProduct>? TopProducts);

/// <param name="Revenue">What arrived, less what went back. Can be negative.</param>
/// <param name="Paid">Payments that arrived in these days, whenever the order was placed.</param>
/// <param name="Refunded">Refunds of these days, whenever the payment arrived. Also those that are on their way.</param>
/// <param name="PreviousRevenue">The revenue of as many days just before.</param>
/// <param name="Days">Every day, the oldest first.</param>
public sealed record SalesFigures(
    decimal Revenue, decimal Paid, decimal Refunded, decimal PreviousRevenue, IReadOnlyList<DailySales> Days);

/// <param name="Day">In Egypt.</param>
/// <param name="Paid">What arrived.</param>
/// <param name="Refunded">What went back.</param>
/// <param name="Orders">How many were placed, also those that were cancelled later.</param>
public sealed record DailySales(DateOnly Day, decimal Paid, decimal Refunded, int Orders)
{
    public decimal Revenue => Paid - Refunded;
}

/// <summary>The orders that were placed in these days, by what became of them until now.</summary>
/// <param name="Placed">All of them.</param>
/// <param name="Completed">The customer has them.</param>
/// <param name="Cancelled">Stopped before they left the store.</param>
/// <param name="Returned">The customer didn't accept them.</param>
/// <param name="Pending">Those of any time that wait for the store or for their payment.</param>
public sealed record OrderFigures(int Placed, int Completed, int Cancelled, int Returned, int Pending);

/// <param name="Total">Of any time.</param>
/// <param name="New">Whose accounts were made in these days.</param>
public sealed record CustomerFigures(int Total, int New);

/// <summary>Active variants, as in the list of what is running low. Drafts are there too.</summary>
/// <param name="Low">Few are left.</param>
/// <param name="Out">None is left.</param>
public sealed record StockFigures(int Low, int Out);

/// <param name="Product">With its name of today.</param>
/// <param name="Quantity">
/// The pieces in orders of these days, without cancelled, refused and unpaid online orders and without what came back.
/// </param>
public sealed record SoldProduct(CatalogReference Product, int Quantity);
