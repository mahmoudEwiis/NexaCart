using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Identity;

internal sealed class PermissionService(ApplicationDbContext db, TimeProvider clock) : IPermissionService
{
    public async Task<IReadOnlyList<string>?> FindForSessionAsync(
        Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var isActive = await db.UserSessions.AnyAsync(
            session => session.Id == sessionId
                && session.UserId == userId
                && session.RevokedAt == null
                && session.ExpiresAt > now
                && db.Users.Any(user => user.Id == userId && user.IsActive),
            cancellationToken);

        return isActive ? await GetForUserAsync(userId, cancellationToken) : null;
    }

    public async Task<IReadOnlyList<string>> GetForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var roles = db.UserRoles.Where(userRole => userRole.UserId == userId);

        var isSuperAdmin = await roles
            .Join(db.Roles, userRole => userRole.RoleId, role => role.Id, (_, role) => role.Name)
            .ContainsAsync(Roles.SuperAdmin, cancellationToken);
        if (isSuperAdmin)
        {
            return Permissions.All;
        }

        return await roles
            .Join(db.RolePermissions, userRole => userRole.RoleId, item => item.RoleId, (_, item) => item.Permission)
            .Distinct()
            .Order()
            .ToListAsync(cancellationToken);
    }
}
