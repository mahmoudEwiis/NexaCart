using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auth;
using NexaCart.Application.Employees;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Identity;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Configurations;

namespace NexaCart.Infrastructure.Employees;

/// <summary>What somebody who manages employees or roles may do.</summary>
internal sealed record Manager(Guid Id, bool IsSuperAdmin, IReadOnlyList<string> Permissions)
{
    public bool Has(IEnumerable<string> permissions) => permissions.All(Permissions.Contains);
}

internal sealed class Managers(ApplicationDbContext db, PermissionService permissions)
{
    /// <summary>
    /// Makes changes of employees and roles wait for each other, then reads again what the manager may do. So two
    /// super admins can't remove each other at the same moment and leave the store without one.
    /// </summary>
    public async Task<Manager> LockAsync(Guid id, string permission, CancellationToken cancellationToken)
    {
        await db.LockAsync("employees", cancellationToken);
        if (!await db.Users.AnyAsync(user => user.Id == id && user.IsActive, cancellationToken))
        {
            throw AuthErrors.SessionEnded();
        }

        var manager = await FindAsync(id, cancellationToken);
        return manager.Permissions.Contains(permission) ? manager : throw EmployeeErrors.NotAllowed();
    }

    public async Task<Manager> FindAsync(Guid id, CancellationToken cancellationToken) => new(
        id,
        await IsSuperAdminAsync(id, cancellationToken),
        await permissions.GetForUserAsync(id, cancellationToken));

    /// <summary>Only for employees who may do nothing that the manager may not.</summary>
    public async Task<bool> CanManageAsync(Manager manager, Guid employeeId, CancellationToken cancellationToken) =>
        manager.Permissions.Contains(Permissions.UsersManage)
        && manager.Id != employeeId
        && (manager.IsSuperAdmin
            || (!await IsSuperAdminAsync(employeeId, cancellationToken)
                && manager.Has(await permissions.GetForUserAsync(employeeId, cancellationToken))));

    private Task<bool> IsSuperAdminAsync(Guid userId, CancellationToken cancellationToken) => db.UserRoles.AnyAsync(
        userRole => userRole.UserId == userId && userRole.RoleId == RoleIds.SuperAdmin, cancellationToken);
}
