using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

/// <summary>Drops the "AspNet" prefix from the Identity tables and adds the store's own user rules.</summary>
internal sealed class IdentityConfiguration :
    IEntityTypeConfiguration<ApplicationUser>,
    IEntityTypeConfiguration<IdentityRole<Guid>>,
    IEntityTypeConfiguration<IdentityUserRole<Guid>>,
    IEntityTypeConfiguration<IdentityUserClaim<Guid>>,
    IEntityTypeConfiguration<IdentityUserLogin<Guid>>,
    IEntityTypeConfiguration<IdentityUserToken<Guid>>,
    IEntityTypeConfiguration<IdentityRoleClaim<Guid>>
{
    public const string EmailIndex = "EmailIndex";

    /// <summary>Named by Identity. The user name is the email.</summary>
    public const string UserNameIndex = "UserNameIndex";

    /// <summary>Named by Identity.</summary>
    public const string RoleNameIndex = "RoleNameIndex";

    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("Users");
        builder.Property(user => user.FullName).HasMaxLength(UserRules.FullNameMaxLength);
        builder.Property(user => user.PhoneNumber).HasMaxLength(20);
        builder.Property(user => user.Language).HasMaxLength(2).IsUnicode(false).HasDefaultValue(Languages.English);

        // Identity checks for a duplicate email before saving; the index stops two sign-ups at the same moment.
        builder.HasIndex(user => user.NormalizedEmail).HasDatabaseName(EmailIndex).IsUnique();
    }

    public void Configure(EntityTypeBuilder<IdentityRole<Guid>> builder)
    {
        builder.ToTable("Roles");

        builder.HasData(
            CreateRole(RoleIds.SuperAdmin, Roles.SuperAdmin),
            CreateRole(RoleIds.StoreManager, Roles.StoreManager),
            CreateRole(RoleIds.ProductManager, Roles.ProductManager),
            CreateRole(RoleIds.OrderManager, Roles.OrderManager),
            CreateRole(RoleIds.InventoryManager, Roles.InventoryManager),
            CreateRole(RoleIds.Customer, Roles.Customer));
    }

    public void Configure(EntityTypeBuilder<IdentityUserRole<Guid>> builder) => builder.ToTable("UserRoles");

    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> builder) => builder.ToTable("UserClaims");

    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder) => builder.ToTable("UserLogins");

    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> builder) => builder.ToTable("UserTokens");

    public void Configure(EntityTypeBuilder<IdentityRoleClaim<Guid>> builder) => builder.ToTable("RoleClaims");

    private static IdentityRole<Guid> CreateRole(Guid id, string name) => new(name)
    {
        Id = id,
        NormalizedName = name.ToUpperInvariant(),
        // Random by default, which would add a change to every migration.
        ConcurrencyStamp = name
    };
}
