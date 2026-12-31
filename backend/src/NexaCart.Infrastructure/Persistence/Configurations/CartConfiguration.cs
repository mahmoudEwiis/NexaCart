using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Coupons;
using NexaCart.Domain.Carts;
using NexaCart.Domain.Catalog;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class CartConfiguration : IEntityTypeConfiguration<Cart>, IEntityTypeConfiguration<CartItem>
{
    private const int Sha256HexLength = 64;

    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.ToTable("Carts", table => table.HasCheckConstraint(
            "CK_Carts_Owner",
            "([UserId] IS NOT NULL AND [GuestTokenHash] IS NULL AND [ExpiresAt] IS NULL) "
            + "OR ([UserId] IS NULL AND [GuestTokenHash] IS NOT NULL AND [ExpiresAt] IS NOT NULL)"));
        builder.Property(cart => cart.GuestTokenHash).HasMaxLength(Sha256HexLength).IsUnicode(false);
        builder.Property(cart => cart.CouponCode).HasMaxLength(CouponRules.CodeMaxLength).IsUnicode(false);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(cart => cart.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(cart => cart.Items).WithOne().HasForeignKey(item => item.CartId);

        // Both are unique among the rows that have a value.
        builder.HasIndex(cart => cart.UserId).IsUnique();
        builder.HasIndex(cart => cart.GuestTokenHash).IsUnique();
        builder.HasIndex(cart => cart.ExpiresAt).HasFilter("[ExpiresAt] IS NOT NULL");
    }

    public void Configure(EntityTypeBuilder<CartItem> builder)
    {
        builder.ToTable("CartItems", table =>
            table.HasCheckConstraint("CK_CartItems_Quantity", "[Quantity] > 0"));
        builder.HasIndex(item => new { item.CartId, item.ProductVariantId }).IsUnique();

        // A cart doesn't keep employees from deleting a variant that was never sold.
        builder.HasOne<ProductVariant>().WithMany()
            .HasForeignKey(item => item.ProductVariantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
