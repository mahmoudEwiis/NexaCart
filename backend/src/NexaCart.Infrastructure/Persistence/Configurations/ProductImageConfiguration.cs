using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Images;
using NexaCart.Domain.Catalog;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("ProductImages");
        builder.Property(image => image.ImageKey).HasMaxLength(ImageRules.KeyMaxLength).IsUnicode(false);
        builder.HasOne<Product>().WithMany(product => product.Images).HasForeignKey(image => image.ProductId);

        builder.HasIndex(image => image.ProductId);
        builder.HasIndex(image => image.ProductId, "IX_ProductImages_ProductId_Primary")
            .IsUnique()
            .HasFilter("[IsPrimary] = 1");
    }
}
