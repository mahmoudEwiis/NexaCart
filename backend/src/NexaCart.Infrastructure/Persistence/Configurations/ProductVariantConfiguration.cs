using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Catalog;
using NexaCart.Domain.Catalog;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class ProductVariantConfiguration
    : IEntityTypeConfiguration<ProductVariant>, IEntityTypeConfiguration<VariantAttributeValue>
{
    public const string SkuIndex = "IX_ProductVariants_Sku";

    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("ProductVariants");
        builder.Property(variant => variant.Sku).HasMaxLength(ProductRules.SkuMaxLength).IsUnicode(false);
        builder.HasIndex(variant => variant.Sku).HasDatabaseName(SkuIndex).IsUnique();
        builder.HasOne<Product>().WithMany(product => product.Variants).HasForeignKey(variant => variant.ProductId);
    }

    public void Configure(EntityTypeBuilder<VariantAttributeValue> builder)
    {
        builder.ToTable("ProductVariantAttributeValues");
        builder.HasKey(value => new { value.VariantId, value.AttributeId });
        builder.Property(value => value.Value).HasMaxLength(ProductRules.AttributeValueMaxLength);
        builder.Property(value => value.ValueAr).HasMaxLength(ProductRules.AttributeValueMaxLength);
        builder.HasOne<ProductVariant>().WithMany(variant => variant.AttributeValues)
            .HasForeignKey(value => value.VariantId);
        builder.HasOne<AttributeDefinition>().WithMany()
            .HasForeignKey(value => value.AttributeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
