using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Catalog;
using NexaCart.Application.Images;
using NexaCart.Domain.Catalog;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public const string NameIndex = "IX_Brands_Name";
    public const string SlugIndex = "IX_Brands_Slug";

    public void Configure(EntityTypeBuilder<Brand> builder)
    {
        builder.ToTable("Brands");
        builder.Property(brand => brand.Name).HasMaxLength(CatalogRules.NameMaxLength);
        builder.Property(brand => brand.NameAr).HasMaxLength(CatalogRules.NameMaxLength);
        builder.Property(brand => brand.Slug).HasMaxLength(CatalogRules.StoredSlugMaxLength).IsUnicode(false);
        builder.Property(brand => brand.Description).HasMaxLength(CatalogRules.DescriptionMaxLength);
        builder.Property(brand => brand.DescriptionAr).HasMaxLength(CatalogRules.DescriptionMaxLength);
        builder.Property(brand => brand.LogoKey).HasMaxLength(ImageRules.KeyMaxLength).IsUnicode(false);

        builder.HasIndex(brand => brand.Name).HasDatabaseName(NameIndex).IsUnique();
        builder.HasIndex(brand => brand.Slug).HasDatabaseName(SlugIndex).IsUnique();
    }
}
