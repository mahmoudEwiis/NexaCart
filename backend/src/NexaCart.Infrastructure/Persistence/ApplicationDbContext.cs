using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using NexaCart.Domain.Carts;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Coupons;
using NexaCart.Domain.Inventory;
using NexaCart.Domain.Notifications;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Domain.Returns;
using NexaCart.Domain.Reviews;
using NexaCart.Domain.Settings;
using NexaCart.Domain.Shipping;
using NexaCart.Domain.Wishlists;
using NexaCart.Infrastructure.Auditing;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<RoleGrant> RolePermissions => Set<RoleGrant>();

    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();

    public DbSet<Governorate> Governorates => Set<Governorate>();

    public DbSet<ShippingRate> ShippingRates => Set<ShippingRate>();

    public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();

    public DbSet<Address> Addresses => Set<Address>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Brand> Brands => Set<Brand>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();

    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    public DbSet<AttributeDefinition> ProductAttributes => Set<AttributeDefinition>();

    public DbSet<InventoryItem> Inventories => Set<InventoryItem>();

    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    public DbSet<Cart> Carts => Set<Cart>();

    public DbSet<Coupon> Coupons => Set<Coupon>();

    public DbSet<CouponProduct> CouponProducts => Set<CouponProduct>();

    public DbSet<CouponCategory> CouponCategories => Set<CouponCategory>();

    public DbSet<CouponUsage> CouponUsages => Set<CouponUsage>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();

    public DbSet<Refund> Refunds => Set<Refund>();

    public DbSet<ReturnRequest> ReturnRequests => Set<ReturnRequest>();

    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();

    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();

    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
        UseRandomIds(builder);
    }

    /// <summary>
    /// Every id comes from Guid.NewGuid. By default, EF Core counts up inside them, and whoever knows one id could
    /// guess the next one.
    /// </summary>
    private static void UseRandomIds(ModelBuilder builder)
    {
        var ids = builder.Model.GetEntityTypes()
            .Select(entity => entity.FindPrimaryKey())
            .Where(key => key is { Properties: [{ ValueGenerated: ValueGenerated.OnAdd }] })
            .Select(key => key!.Properties[0])
            .Where(id => id.ClrType == typeof(Guid));
        foreach (var id in ids)
        {
            id.SetValueGeneratorFactory((_, _) => new GuidValueGenerator());
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // Every decimal in the store is an amount of money unless its configuration says otherwise.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
}
