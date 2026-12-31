using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Employees;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Identity;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Configurations;

namespace NexaCart.Infrastructure.Employees;

internal sealed class RoleService(ApplicationDbContext db, Managers managers, IAuditLog audit) : IRoleService
{
    private const string EntityName = "Role";

    public async Task<IReadOnlyList<RoleResponse>> GetAllAsync(CancellationToken cancellationToken) =>
        await ReadAsync(db.Roles.Where(role => role.Id != RoleIds.Customer), cancellationToken);

    public async Task<RoleResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        (await ReadAsync(db.Roles.Where(role => role.Id == id && role.Id != RoleIds.Customer), cancellationToken))
            .SingleOrDefault() ?? throw RoleErrors.NotFound();

    public async Task<RoleResponse> CreateAsync(
        RoleRequest request, int managerId, CancellationToken cancellationToken)
    {
        var id = await SaveAsync(managerId, async (manager, ct) =>
        {
            var permissions = Permissions.WithRequired(request.Permissions);
            CheckMayChange(manager, permissions);

            var role = new IdentityRole<int>();
            Rename(role, request.Name);
            db.Roles.Add(role);
            await db.SaveChangesAsync(ct);

            db.RolePermissions.AddRange(Grant(role.Id, permissions));
            audit.Record(AuditActions.RoleCreated, EntityName, role.Id, new { name = role.Name, permissions });
            await db.SaveChangesAsync(ct);
            return role.Id;
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task<RoleResponse> UpdateAsync(
        int id, RoleRequest request, int managerId, CancellationToken cancellationToken)
    {
        await SaveAsync(managerId, async (manager, ct) =>
        {
            var role = await FindAsync(id, ct);
            if (id == RoleIds.SuperAdmin || (IsBuiltIn(id) && role.Name != request.Name.Trim()))
            {
                throw RoleErrors.BuiltIn();
            }

            if (role.ConcurrencyStamp != request.Version)
            {
                throw RoleErrors.Changed();
            }

            var current = await db.RolePermissions
                .Where(grant => grant.RoleId == id)
                .ToListAsync(ct);
            var permissions = Permissions.WithRequired(request.Permissions);
            var added = permissions.Except(current.Select(grant => grant.Permission)).ToList();
            var removed = current.Where(grant => !permissions.Contains(grant.Permission)).ToList();
            CheckMayChange(manager, [.. added, .. removed.Select(grant => grant.Permission)]);

            var oldName = role.Name;
            Rename(role, request.Name);
            if (added.Count == 0 && removed.Count == 0 && role.Name == oldName)
            {
                return id;
            }

            role.ConcurrencyStamp = Guid.NewGuid().ToString();
            db.RolePermissions.AddRange(Grant(id, added));
            db.RolePermissions.RemoveRange(removed);
            audit.Record(AuditActions.RoleChanged, EntityName, id, new
            {
                name = role.Name,
                oldName,
                added,
                removed = removed.Select(grant => grant.Permission)
            });
            await db.SaveChangesAsync(ct);
            return id;
        }, cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public Task DeleteAsync(int id, int managerId, CancellationToken cancellationToken) =>
        SaveAsync(managerId, async (manager, ct) =>
        {
            var role = await FindAsync(id, ct);
            if (IsBuiltIn(id))
            {
                throw RoleErrors.BuiltIn();
            }

            // Identity would take the role away from everybody.
            if (await db.UserRoles.AnyAsync(userRole => userRole.RoleId == id, ct))
            {
                throw RoleErrors.InUse();
            }

            var grants = await db.RolePermissions.Where(grant => grant.RoleId == id).ToListAsync(ct);
            CheckMayChange(manager, grants.Select(grant => grant.Permission));

            db.RolePermissions.RemoveRange(grants);
            db.Roles.Remove(role);
            audit.Record(AuditActions.RoleDeleted, EntityName, id, new { name = role.Name });
            await db.SaveChangesAsync(ct);
            return id;
        }, cancellationToken);

    private async Task<int> SaveAsync(
        int managerId, Func<Manager, CancellationToken, Task<int>> change, CancellationToken cancellationToken)
    {
        try
        {
            return await db.InTransactionAsync(
                async ct => await change(await managers.LockAsync(managerId, Permissions.RolesManage, ct), ct),
                cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateIn(IdentityConfiguration.RoleNameIndex))
        {
            throw RoleErrors.NameTaken(exception);
        }
    }

    private async Task<IdentityRole<int>> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Roles.SingleOrDefaultAsync(role => role.Id == id && role.Id != RoleIds.Customer, cancellationToken)
        ?? throw RoleErrors.NotFound();

    private static void CheckMayChange(Manager manager, IEnumerable<string> permissions)
    {
        if (!manager.Has(permissions))
        {
            throw EmployeeErrors.NotAllowed();
        }
    }

    private static void Rename(IdentityRole<int> role, string name)
    {
        role.Name = name.Trim();
        role.NormalizedName = role.Name.ToUpperInvariant();
    }

    private static IEnumerable<RoleGrant> Grant(int roleId, IEnumerable<string> permissions) =>
        permissions.Select(permission => new RoleGrant { RoleId = roleId, Permission = permission });

    private static bool IsBuiltIn(int id) => id <= RoleIds.LastBuiltIn;

    private async Task<List<RoleResponse>> ReadAsync(
        IQueryable<IdentityRole<int>> roles, CancellationToken cancellationToken)
    {
        var found = await roles
            .OrderBy(role => role.Id)
            .Select(role => new
            {
                role.Id,
                role.Name,
                role.ConcurrencyStamp,
                Permissions = db.RolePermissions
                    .Where(grant => grant.RoleId == role.Id)
                    .Select(grant => grant.Permission)
                    .ToList(),
                EmployeeCount = db.UserRoles.Count(userRole => userRole.RoleId == role.Id)
            })
            .ToListAsync(cancellationToken);
        return
        [
            .. found.Select(role => new RoleResponse(
                role.Id,
                role.Name!,
                IsBuiltIn(role.Id),
                role.Id != RoleIds.SuperAdmin,
                role.Id == RoleIds.SuperAdmin
                    ? Permissions.All
                    : [.. Permissions.All.Where(role.Permissions.Contains)],
                role.EmployeeCount,
                role.ConcurrencyStamp ?? ""))
        ];
    }
}
