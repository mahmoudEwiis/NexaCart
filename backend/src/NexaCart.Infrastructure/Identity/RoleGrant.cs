namespace NexaCart.Infrastructure.Identity;

/// <summary>Allows a role to do one thing. Super admins have no rows, because they can do everything.</summary>
public sealed class RoleGrant
{
    public Guid RoleId { get; init; }

    /// <summary>One of <see cref="Application.Users.Permissions"/>.</summary>
    public required string Permission { get; init; }
}
