using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Coupons;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Coupons;
using NexaCart.Domain.Orders;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public const string CodeIndex = "IX_Coupons_Code";

    public void Configure(EntityTypeBuilder<Coupon> builder)
    {
        builder.ToTable("Coupons", table =>
            table.HasCheckConstraint("CK_Coupons_UsedCount", "[UsedCount] >= 0"));
        builder.Property(coupon => coupon.Code).HasMaxLength(CouponRules.CodeMaxLength).IsUnicode(false);
        builder.Property(coupon => coupon.DiscountType).HasConversion<string>().HasMaxLength(20).IsUnicode(false);

        builder.HasIndex(coupon => coupon.Code).HasDatabaseName(CodeIndex).IsUnique();
        builder.HasMany(coupon => coupon.Products).WithOne().HasForeignKey(link => link.CouponId);
        builder.HasMany(coupon => coupon.Categories).WithOne().HasForeignKey(link => link.CouponId);
    }
}

internal sealed class CouponUsageConfiguration : IEntityTypeConfiguration<CouponUsage>
{
    public const string CouponKey = "FK_CouponUsages_Coupons_CouponId";

    public void Configure(EntityTypeBuilder<CouponUsage> builder)
    {
        builder.ToTable("CouponUsages");
        builder.HasIndex(usage => new { usage.CouponId, usage.UserId });
        // The last line of defence against counting an order twice.
        builder.HasIndex(usage => usage.OrderId).IsUnique();
        builder.HasOne<Coupon>().WithMany()
            .HasForeignKey(usage => usage.CouponId)
            .HasConstraintName(CouponKey)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(usage => usage.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Order>().WithMany()
            .HasForeignKey(usage => usage.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>
/// The product can't be deleted meanwhile. Without its last restriction, the coupon would suddenly be for everything.
/// </summary>
internal sealed class CouponProductConfiguration : IEntityTypeConfiguration<CouponProduct>
{
    public const string ProductKey = "FK_CouponProducts_Products_ProductId";

    public void Configure(EntityTypeBuilder<CouponProduct> builder)
    {
        builder.ToTable("CouponProducts");
        builder.HasKey(link => new { link.CouponId, link.ProductId });
        builder.HasOne<Product>().WithMany()
            .HasForeignKey(link => link.ProductId)
            .HasConstraintName(ProductKey)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>The category can't be deleted meanwhile, for the same reason.</summary>
internal sealed class CouponCategoryConfiguration : IEntityTypeConfiguration<CouponCategory>
{
    public const string CategoryKey = "FK_CouponCategories_Categories_CategoryId";

    public void Configure(EntityTypeBuilder<CouponCategory> builder)
    {
        builder.ToTable("CouponCategories");
        builder.HasKey(link => new { link.CouponId, link.CategoryId });
        builder.HasOne<Category>().WithMany()
            .HasForeignKey(link => link.CategoryId)
            .HasConstraintName(CategoryKey)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
