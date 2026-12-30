namespace NexaCart.Infrastructure.Identity;

/// <summary>The first employee account. Comes from user secrets or environment variables, never from appsettings.</summary>
public sealed class SuperAdminOptions
{
    public const string SectionName = "SuperAdmin";

    public string? Email { get; init; }

    public string? Password { get; init; }

    public string FullName { get; init; } = "Super Admin";
}
