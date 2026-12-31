namespace NexaCart.Infrastructure.Identity;

/// <summary>The first employee account. Comes from appsettings.Local.json or environment variables, never from the repository.</summary>
public sealed class SuperAdminOptions
{
    public const string SectionName = "SuperAdmin";

    public string? Email { get; init; }

    public string? Password { get; init; }

    public string FullName { get; init; } = "Super Admin";
}
