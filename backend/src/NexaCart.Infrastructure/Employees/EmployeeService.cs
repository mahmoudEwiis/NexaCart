using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Employees;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Email;
using NexaCart.Infrastructure.Identity;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Configurations;

namespace NexaCart.Infrastructure.Employees;

internal sealed class EmployeeService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    UserCreator creator,
    Managers managers,
    PermissionService permissions,
    AccountStatus status,
    IAuditLog audit,
    AccountEmails emails) : IEmployeeService
{
    public async Task<PagedResult<EmployeeSummary>> GetAllAsync(
        EmployeesQuery query, CancellationToken cancellationToken)
    {
        var employees = Employees();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            employees = employees.Where(user =>
                user.FullName.Contains(search)
                || user.Email!.Contains(search)
                || user.PhoneNumber!.Contains(search));
        }

        if (query.RoleId is not null)
        {
            employees = employees.Where(user => db.UserRoles.Any(
                userRole => userRole.UserId == user.Id && userRole.RoleId == query.RoleId));
        }

        if (query.IsActive is not null)
        {
            employees = employees.Where(user => user.IsActive == query.IsActive);
        }

        var totalCount = await employees.CountAsync(cancellationToken);
        var page = await Summarize(employees
                .OrderByDescending(user => user.CreatedAt)
                .ThenByDescending(user => user.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<EmployeeSummary>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<EmployeeResponse> GetAsync(Guid id, Guid readerId, CancellationToken cancellationToken)
    {
        var employee = await Summarize(Employees().Where(user => user.Id == id))
            .SingleOrDefaultAsync(cancellationToken) ?? throw EmployeeErrors.NotFound();
        var reader = await managers.FindAsync(readerId, cancellationToken);
        return new EmployeeResponse(
            employee,
            await permissions.GetForUserAsync(id, cancellationToken),
            await db.UserSessions
                .Where(session => session.UserId == id)
                .MaxAsync(session => (DateTimeOffset?)session.LastUsedAt, cancellationToken),
            await managers.CanManageAsync(reader, id, cancellationToken),
            employee.IsActive ? null : await status.FindDeactivationAsync(id, cancellationToken));
    }

    public async Task<EmployeeResponse> InviteAsync(
        EmployeeRequest request, Guid managerId, CancellationToken cancellationToken)
    {
        var user = await creator.CreateAsync(
            new ApplicationUser
            {
                FullName = request.FullName,
                Email = request.Email,
                PhoneNumber = UserRules.NormalizePhoneNumber(request.PhoneNumber),
                Language = request.Language
            },
            password: null,
            async ct =>
            {
                var manager = await managers.LockAsync(managerId, Permissions.UsersManage, ct);
                var roles = await FindRolesAsync(request.RoleIds, ct);
                await CheckMayGiveAsync(manager, [.. roles.Select(role => role.Id)], ct);
                return [.. roles.Select(role => role.Name!)];
            },
            cancellationToken);

        await SendInvitationAsync(user);
        return await GetAsync(user.Id, managerId, cancellationToken);
    }

    public async Task ResendInvitationAsync(Guid id, Guid managerId, CancellationToken cancellationToken)
    {
        var user = await ChangeAsync(id, managerId, _ => FindUserAsync(id), cancellationToken);
        if (user.PasswordHash is not null)
        {
            throw EmployeeErrors.AlreadyJoined();
        }

        // The link wouldn't work.
        if (!user.IsActive)
        {
            throw EmployeeErrors.Inactive();
        }

        await SendInvitationAsync(user);
    }

    public async Task<EmployeeResponse> SetRolesAsync(
        Guid id, EmployeeRolesRequest request, Guid managerId, CancellationToken cancellationToken)
    {
        await ChangeAsync(id, managerId, async ct =>
        {
            var manager = await managers.FindAsync(managerId, ct);
            var chosen = await FindRolesAsync(request.RoleIds, ct);
            var current = await db.UserRoles
                .Where(userRole => userRole.UserId == id && userRole.RoleId != RoleIds.Customer)
                .Join(db.Roles, userRole => userRole.RoleId, role => role.Id, (_, role) => role)
                .ToListAsync(ct);
            var added = chosen.ExceptBy(current.Select(role => role.Id), role => role.Id).ToList();
            var removed = current.ExceptBy(chosen.Select(role => role.Id), role => role.Id).ToList();
            if (added.Count == 0 && removed.Count == 0)
            {
                return false;
            }

            await CheckMayGiveAsync(manager, [.. added.Select(role => role.Id)], ct);
            db.UserRoles.AddRange(added.Select(role => new IdentityUserRole<Guid> { UserId = id, RoleId = role.Id }));
            db.UserRoles.RemoveRange(
                removed.Select(role => new IdentityUserRole<Guid> { UserId = id, RoleId = role.Id }));
            audit.Record(AuditActions.EmployeeRolesChanged, AccountStatus.EntityName, id, new
            {
                added = added.Select(role => role.Name),
                removed = removed.Select(role => role.Name)
            });
            await db.SaveChangesAsync(ct);
            return true;
        }, cancellationToken);

        return await GetAsync(id, managerId, cancellationToken);
    }

    public async Task<EmployeeResponse> ChangeStatusAsync(
        Guid id, AccountStatusRequest request, Guid managerId, CancellationToken cancellationToken)
    {
        await ChangeAsync(id, managerId, async ct =>
        {
            await status.ChangeAsync(
                id,
                request,
                request.IsActive ? AuditActions.EmployeeActivated : AuditActions.EmployeeDeactivated,
                ct);
            return true;
        }, cancellationToken);

        return await GetAsync(id, managerId, cancellationToken);
    }

    /// <summary>Runs the change when the manager may do it.</summary>
    private Task<T> ChangeAsync<T>(
        Guid id, Guid managerId, Func<CancellationToken, Task<T>> change, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async ct =>
        {
            var manager = await managers.LockAsync(managerId, Permissions.UsersManage, ct);
            if (!await Employees().AnyAsync(user => user.Id == id, ct))
            {
                throw EmployeeErrors.NotFound();
            }

            if (id == managerId)
            {
                throw EmployeeErrors.Yourself();
            }

            if (!await managers.CanManageAsync(manager, id, ct))
            {
                throw EmployeeErrors.NotAllowed();
            }

            return await change(ct);
        }, cancellationToken);

    private async Task<List<IdentityRole<Guid>>> FindRolesAsync(
        IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        var roles = await db.Roles
            .Where(role => ids.Contains(role.Id) && role.Id != RoleIds.Customer)
            .ToListAsync(cancellationToken);
        return roles.Count == ids.Distinct().Count() ? roles : throw RoleErrors.Unknown();
    }

    private async Task CheckMayGiveAsync(
        Manager manager, IReadOnlyList<Guid> roleIds, CancellationToken cancellationToken)
    {
        if (manager.IsSuperAdmin)
        {
            return;
        }

        var given = await db.RolePermissions
            .Where(grant => roleIds.Contains(grant.RoleId))
            .Select(grant => grant.Permission)
            .ToListAsync(cancellationToken);
        if (roleIds.Contains(RoleIds.SuperAdmin) || !manager.Has(given))
        {
            throw EmployeeErrors.NotAllowed();
        }
    }

    private async Task SendInvitationAsync(ApplicationUser user) => emails.SendInvitation(
        user,
        await users.GenerateUserTokenAsync(user, TokenOptions.DefaultProvider, AccountEmails.InvitationPurpose));

    private async Task<ApplicationUser> FindUserAsync(Guid id) =>
        await users.FindByIdAsync(id.ToString()) ?? throw EmployeeErrors.NotFound();

    /// <summary>Whoever has a role besides being a customer.</summary>
    private IQueryable<ApplicationUser> Employees() => db.Users.Where(user => db.UserRoles.Any(
        userRole => userRole.UserId == user.Id && userRole.RoleId != RoleIds.Customer));

    private IQueryable<EmployeeSummary> Summarize(IQueryable<ApplicationUser> employees) =>
        employees.Select(user => new EmployeeSummary(
            user.Id,
            user.FullName,
            user.Email!,
            user.PhoneNumber,
            user.IsActive,
            user.PasswordHash == null,
            db.UserRoles
                .Where(userRole => userRole.UserId == user.Id && userRole.RoleId != RoleIds.Customer)
                .Join(db.Roles, userRole => userRole.RoleId, role => role.Id, (_, role) => role)
                .OrderBy(role => role.Name)
                .Select(role => new RoleReference(role.Id, role.Name!))
                .ToList(),
            user.CreatedAt));
}
