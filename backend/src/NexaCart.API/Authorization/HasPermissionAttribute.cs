using Microsoft.AspNetCore.Authorization;

namespace NexaCart.API.Authorization;

/// <summary>Allows only employees with at least one of the permissions in <see cref="Application.Users.Permissions"/>.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute(params string[] permissions)
    : AuthorizeAttribute, IAuthorizationRequirement, IAuthorizationRequirementData
{
    public IReadOnlyList<string> Permissions { get; } = permissions;

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [this];
}
