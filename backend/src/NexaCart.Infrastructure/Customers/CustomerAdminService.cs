using System.Globalization;
using System.Text.Json;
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

internal sealed class CustomerAdminService(
    ApplicationDbContext db, SessionService sessions, IAuditLog audit, TimeProvider clock) : ICustomerAdminService
{
    /// <summary>The name of users in the audit log.</summary>
    private const string EntityName = "User";

    private sealed record StatusDetails(string? Reason);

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
            summary.IsActive ? null : await FindDeactivationAsync(id, cancellationToken));
    }

    public async Task<CustomerResponse> ChangeStatusAsync(
        int id, CustomerStatusRequest request, CancellationToken cancellationToken)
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
            var now = clock.GetUtcNow();
            var stamp = Guid.NewGuid().ToString();
            // The stamp makes Identity refuse to save a user that it loaded before this change.
            var changed = await db.Users
                .Where(user => user.Id == id && user.IsActive != request.IsActive)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(user => user.IsActive, request.IsActive)
                        .SetProperty(user => user.ConcurrencyStamp, stamp)
                        .SetProperty(user => user.UpdatedAt, now),
                    ct) > 0;
            if (!changed)
            {
                return false;
            }

            if (!request.IsActive)
            {
                await sessions.RevokeAllAsync(id, exceptId: null, ct);
            }

            audit.Record(
                request.IsActive ? AuditActions.CustomerActivated : AuditActions.CustomerDeactivated,
                EntityName,
                id,
                new StatusDetails(request.Reason.TrimToNull()));
            await db.SaveChangesAsync(ct);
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

    private async Task<DeactivationResponse?> FindDeactivationAsync(int id, CancellationToken cancellationToken)
    {
        var entityId = id.ToString(CultureInfo.InvariantCulture);
        var entry = await db.AuditLogs
            .Where(entry => entry.EntityName == EntityName
                && entry.EntityId == entityId
                && entry.Action == AuditActions.CustomerDeactivated)
            .OrderByDescending(entry => entry.Id)
            .Select(entry => new
            {
                entry.Details,
                entry.CreatedAt,
                UserName = db.Users
                    .Where(user => user.Id == entry.UserId)
                    .Select(user => user.FullName)
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (entry is null)
        {
            return null;
        }

        var details = entry.Details is null
            ? null
            : JsonSerializer.Deserialize<StatusDetails>(entry.Details, JsonSerializerOptions.Web);
        return new DeactivationResponse(details?.Reason, entry.UserName, entry.CreatedAt);
    }
}
