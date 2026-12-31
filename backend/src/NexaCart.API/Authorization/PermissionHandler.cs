using Microsoft.AspNetCore.Authorization;
using NexaCart.Application.Auth;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Users;

namespace NexaCart.API.Authorization;

/// <summary>
/// Reads the permissions from the database on every request instead of trusting the access token, so removing a role,
/// disabling an employee or ending a session works at once.
/// </summary>
public sealed class PermissionHandler(
    IPermissionService permissions, ICurrentUser currentUser, IHttpContextAccessor accessor)
    : AuthorizationHandler<HasPermissionAttribute>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, HasPermissionAttribute requirement)
    {
        // Leaves anonymous requests to the default 401.
        if (context.User.Identity is not { IsAuthenticated: true })
        {
            return;
        }

        var granted = await permissions.FindForSessionAsync(
            currentUser.Id, currentUser.SessionId, accessor.HttpContext?.RequestAborted ?? CancellationToken.None)
            ?? throw AuthErrors.SessionEnded();

        if (requirement.Permissions.Any(granted.Contains))
        {
            context.Succeed(requirement);
        }
    }
}
