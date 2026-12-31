using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Catalog;
using NexaCart.Domain.Catalog;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public const string SlugIndex = "IX_Products_Slug";

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.Property(product => product.Name).HasMaxLength(ProductRules.NameMaxLength);
        builder.Property(product => product.NameAr).HasMaxLength(ProductRules.NameMaxLength);
        builder.Property(product => product.Slug).HasMaxLength(CatalogRules.StoredSlugMaxLength).IsUnicode(false);
        // Longer than nvarchar(n) allows; the validator limits the length.
        builder.Property(product => product.Description);
        builder.Property(product => product.DescriptionAr);
        builder.Property(product => product.MetaTitle).HasMaxLength(ProductRules.MetaTitleMaxLength);
        builder.Property(product => product.MetaDescription).HasMaxLength(ProductRules.MetaDescriptionMaxLength);
        builder.Property(product => product.Version).IsRowVersion();

        builder.HasIndex(product => product.Slug).HasDatabaseName(SlugIndex).IsUnique();
        builder.HasOne<Brand>().WithMany()
            .HasForeignKey(product => product.BrandId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(product => product.Categories).WithMany().UsingEntity<Dictionary<string, object>>(
            "ProductCategories",
            link => link.HasOne<Category>().WithMany().HasForeignKey("CategoryId").OnDelete(DeleteBehavior.Restrict),
            link => link.HasOne<Product>().WithMany().HasForeignKey("ProductId").OnDelete(DeleteBehavior.Cascade),
            link => link.HasKey("ProductId", "CategoryId"));
    }
}
