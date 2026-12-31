using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Wishlists;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class WishlistItemConfiguration : IEntityTypeConfiguration<WishlistItem>
{
    public void Configure(EntityTypeBuilder<WishlistItem> builder)
    {
        builder.ToTable("WishlistItems");
        builder.HasKey(item => new { item.UserId, item.ProductId });
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.UserId);
        builder.HasOne<Product>().WithMany().HasForeignKey(item => item.ProductId);
    }
}
