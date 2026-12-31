using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Catalog;
using NexaCart.Domain.Catalog;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class AttributeDefinitionConfiguration : IEntityTypeConfiguration<AttributeDefinition>
{
    public const string NameIndex = "IX_ProductAttributes_Name";

    public void Configure(EntityTypeBuilder<AttributeDefinition> builder)
    {
        builder.ToTable("ProductAttributes");
        builder.Property(attribute => attribute.Name).HasMaxLength(ProductRules.AttributeNameMaxLength);
        builder.Property(attribute => attribute.NameAr).HasMaxLength(ProductRules.AttributeNameMaxLength);
        builder.HasIndex(attribute => attribute.Name).HasDatabaseName(NameIndex).IsUnique();
    }
}
