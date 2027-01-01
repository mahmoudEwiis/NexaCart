using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

/// <summary>
/// The starting permissions of each role. The database is what counts after that: changing a list here adds a
/// migration that changes existing stores too.
/// </summary>
internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RoleGrant>
{
    private static readonly string[] StoreManager =
    [
        .. Permissions.All.Except(
            [Permissions.UsersManage, Permissions.RolesManage, Permissions.AuditRead])
    ];

    private static readonly string[] ProductManager =
    [
        Permissions.DashboardRead,
        Permissions.ProductsRead, Permissions.ProductsCreate, Permissions.ProductsUpdate, Permissions.ProductsDelete,
        Permissions.CategoriesManage, Permissions.BrandsManage,
        Permissions.ProductReportsRead
    ];

    private static readonly string[] OrderManager =
    [
        Permissions.DashboardRead,
        Permissions.OrdersRead, Permissions.OrdersUpdateStatus, Permissions.ReturnsManage,
        Permissions.CustomersRead,
        Permissions.SalesReportsRead
    ];

    private static readonly string[] InventoryManager =
    [
        Permissions.DashboardRead,
        Permissions.ProductsRead,
        Permissions.InventoryRead, Permissions.InventoryAdjust,
        Permissions.InventoryReportsRead
    ];

    public void Configure(EntityTypeBuilder<RoleGrant> builder)
    {
        builder.ToTable("RolePermissions");
        builder.HasKey(item => new { item.RoleId, item.Permission });
        builder.Property(item => item.Permission).HasMaxLength(50).IsUnicode(false);
        builder.HasOne<IdentityRole<Guid>>().WithMany().HasForeignKey(item => item.RoleId);

        builder.HasData(
        [
            .. Create(RoleIds.StoreManager, StoreManager),
            .. Create(RoleIds.ProductManager, ProductManager),
            .. Create(RoleIds.OrderManager, OrderManager),
            .. Create(RoleIds.InventoryManager, InventoryManager)
        ]);
    }

    private static IEnumerable<RoleGrant> Create(Guid roleId, string[] permissions) =>
        permissions.Select(permission => new RoleGrant { RoleId = roleId, Permission = permission });
}
