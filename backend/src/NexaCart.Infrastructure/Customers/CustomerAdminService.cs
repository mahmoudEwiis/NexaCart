using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Customers;
using NexaCart.Application.Users;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Infrastructure.Identity;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Customers;

internal sealed class CustomerAdminService(ApplicationDbContext db, AccountStatus status) : ICustomerAdminService
{
    public async Task<PagedResult<CustomerSummary>> GetAllAsync(
        CustomersQuery query, CancellationToken cancellationToken)
    {
        var customers = Find(query.Search);
        if (query.IsActive is not null)
        {
            customers = customers.Where(user => user.IsActive == query.IsActive);
        }

        var totalCount = await customers.CountAsync(cancellationToken);
        var buyers = WithOrders(customers);
        var sorted = query.Sort switch
        {
            CustomerSort.HighestPaid => buyers
                .OrderByDescending(buyer => buyer.PaidTotal)
                .ThenByDescending(buyer => buyer.User.CreatedAt),
            CustomerSort.LastOrder => buyers
                .OrderByDescending(buyer => buyer.LastOrderAt)
                .ThenByDescending(buyer => buyer.User.CreatedAt),
            _ => buyers.OrderByDescending(buyer => buyer.User.CreatedAt)
        };
        var page = await Summarize(sorted
                .ThenByDescending(buyer => buyer.User.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<CustomerSummary>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<CustomerCounts> CountAsync(CustomerCountsQuery query, CancellationToken cancellationToken)
    {
        var counts = await Find(query.Search)
            .GroupBy(user => user.IsActive)
            .Select(group => new { IsActive = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.IsActive, group => group.Count, cancellationToken);
        return new CustomerCounts(counts.GetValueOrDefault(true), counts.GetValueOrDefault(false));
    }

    public async Task<CustomerResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var customer = db.Customers().Where(user => user.Id == id);
        var summary = await Summarize(WithOrders(customer)).SingleOrDefaultAsync(cancellationToken)
            ?? throw CustomerErrors.NotFound();
        var more = await customer
            .Select(user => new
            {
                user.EmailConfirmed,
                user.Language,
                Cancelled = db.Orders.Count(
                    order => order.UserId == id && order.Status == OrderStatus.Cancelled),
                Returned = db.Orders.Count(
                    order => order.UserId == id && order.Status == OrderStatus.Returned)
            })
            .SingleAsync(cancellationToken);

        return new CustomerResponse(
            summary,
            more.EmailConfirmed,
            more.Language,
            more.Cancelled,
            more.Returned,
            summary.IsActive ? null : await status.FindDeactivationAsync(id, cancellationToken));
    }

    public async Task<CustomerResponse> ChangeStatusAsync(
        Guid id, AccountStatusRequest request, CancellationToken cancellationToken)
    {
        var customer = await Summarize(WithOrders(db.Customers().Where(user => user.Id == id)))
            .SingleOrDefaultAsync(cancellationToken) ?? throw CustomerErrors.NotFound();

        // Otherwise somebody who may only manage customers could lock out the super admin.
        if (customer.IsEmployee)
        {
            throw CustomerErrors.IsEmployee();
        }

        await db.InTransactionAsync(async ct =>
        {
            await status.ChangeAsync(
                id,
                request,
                request.IsActive ? AuditActions.CustomerActivated : AuditActions.CustomerDeactivated,
                ct);
            return true;
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    private IQueryable<ApplicationUser> Find(string? search)
    {
        var customers = db.Customers();
        if (string.IsNullOrWhiteSpace(search))
        {
            return customers;
        }

        search = search.Trim();
        return customers.Where(user =>
            user.FullName.Contains(search)
            || user.Email!.Contains(search)
            || user.PhoneNumber!.Contains(search));
    }

    private IQueryable<Buyer> WithOrders(IQueryable<ApplicationUser> customers) =>
        customers.Select(user => new Buyer
        {
            User = user,
            OrderCount = db.Orders.Count(order => order.UserId == user.Id),
            PaidTotal = db.Payments
                .Where(payment => payment.Status == PaymentStatus.Paid
                    && db.Orders.Any(order => order.Id == payment.OrderId && order.UserId == user.Id))
                .Sum(payment => payment.Amount - payment.RefundedAmount),
            LastOrderAt = db.Orders
                .Where(order => order.UserId == user.Id)
                .Max(order => (DateTimeOffset?)order.CreatedAt)
        });

    private IQueryable<CustomerSummary> Summarize(IQueryable<Buyer> buyers) =>
        buyers.Select(buyer => new CustomerSummary(
            buyer.User.Id,
            buyer.User.FullName,
            buyer.User.Email!,
            buyer.User.PhoneNumber,
            buyer.User.IsActive,
            db.UserRoles.Any(userRole => userRole.UserId == buyer.User.Id
                && db.Roles.Any(role => role.Id == userRole.RoleId && role.Name != Roles.Customer)),
            buyer.OrderCount,
            buyer.PaidTotal,
            buyer.LastOrderAt,
            buyer.User.CreatedAt));

    /// <summary>What a list can be sorted by. The database can't sort by what a constructor got.</summary>
    private sealed class Buyer
    {
        public required ApplicationUser User { get; init; }

        public required int OrderCount { get; init; }

        public required decimal PaidTotal { get; init; }

        public required DateTimeOffset? LastOrderAt { get; init; }
    }
}
