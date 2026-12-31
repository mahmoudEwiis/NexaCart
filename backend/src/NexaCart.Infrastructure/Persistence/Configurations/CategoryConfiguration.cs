using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Catalog;
using NexaCart.Application.Images;
using NexaCart.Domain.Catalog;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public const string SlugIndex = "IX_Categories_Slug";

    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");
        builder.Property(category => category.Name).HasMaxLength(CatalogRules.NameMaxLength);
        builder.Property(category => category.NameAr).HasMaxLength(CatalogRules.NameMaxLength);
        builder.Property(category => category.Slug).HasMaxLength(CatalogRules.StoredSlugMaxLength).IsUnicode(false);
        builder.Property(category => category.Description).HasMaxLength(CatalogRules.DescriptionMaxLength);
        builder.Property(category => category.DescriptionAr).HasMaxLength(CatalogRules.DescriptionMaxLength);
        builder.Property(category => category.ImageKey).HasMaxLength(ImageRules.KeyMaxLength).IsUnicode(false);

        builder.HasIndex(category => category.Slug).HasDatabaseName(SlugIndex).IsUnique();
        builder.HasOne<Category>().WithMany()
            .HasForeignKey(category => category.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
