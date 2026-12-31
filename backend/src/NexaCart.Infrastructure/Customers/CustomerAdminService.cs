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
        var customers = Customers();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            customers = customers.Where(user =>
                user.FullName.Contains(search)
                || user.Email!.Contains(search)
                || user.PhoneNumber!.Contains(search));
        }

        if (query.IsActive is not null)
        {
            customers = customers.Where(user => user.IsActive == query.IsActive);
        }

        var totalCount = await customers.CountAsync(cancellationToken);
        var page = await Summarize(customers
                .OrderByDescending(user => user.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<CustomerSummary>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<CustomerResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var customer = Customers().Where(user => user.Id == id);
        var summary = await Summarize(customer).SingleOrDefaultAsync(cancellationToken)
            ?? throw CustomerErrors.NotFound();
        var more = await customer
            .Select(user => new
            {
                user.EmailConfirmed,
                user.Language,
                Cancelled = db.Orders.Count(
                    order => order.UserId == id && order.Status == OrderStatus.Cancelled),
                Returned = db.Orders.Count(
                    order => order.UserId == id && order.Status == OrderStatus.Returned),
                Paid = db.Payments
                    .Where(payment => payment.Status == PaymentStatus.Paid
                        && db.Orders.Any(order => order.Id == payment.OrderId && order.UserId == id))
                    .Sum(payment => payment.Amount - payment.RefundedAmount)
            })
            .SingleAsync(cancellationToken);

        return new CustomerResponse(
            summary,
            more.EmailConfirmed,
            more.Language,
            await IsEmployeeAsync(id, cancellationToken),
            more.Cancelled,
            more.Returned,
            more.Paid,
            summary.IsActive ? null : await status.FindDeactivationAsync(id, cancellationToken));
    }

    public async Task<CustomerResponse> ChangeStatusAsync(
        int id, AccountStatusRequest request, CancellationToken cancellationToken)
    {
        if (!await Customers().AnyAsync(user => user.Id == id, cancellationToken))
        {
            throw CustomerErrors.NotFound();
        }

        // Otherwise somebody who may only manage customers could lock out the super admin.
        if (await IsEmployeeAsync(id, cancellationToken))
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

    /// <summary>Whoever registered in the store or ordered something. Employees can do both.</summary>
    private IQueryable<ApplicationUser> Customers() => db.Users.Where(user =>
        db.UserRoles.Any(userRole => userRole.UserId == user.Id
            && db.Roles.Any(role => role.Id == userRole.RoleId && role.Name == Roles.Customer))
        || db.Orders.Any(order => order.UserId == user.Id));

    private Task<bool> IsEmployeeAsync(int id, CancellationToken cancellationToken) =>
        db.UserRoles.AnyAsync(
            userRole => userRole.UserId == id
                && db.Roles.Any(role => role.Id == userRole.RoleId && role.Name != Roles.Customer),
            cancellationToken);

    private IQueryable<CustomerSummary> Summarize(IQueryable<ApplicationUser> customers) =>
        customers.Select(user => new CustomerSummary(
            user.Id,
            user.FullName,
            user.Email!,
            user.PhoneNumber,
            user.IsActive,
            db.Orders.Count(order => order.UserId == user.Id),
            user.CreatedAt));
}
