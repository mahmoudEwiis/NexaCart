using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Inventory;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Inventory;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class InventoryConfiguration
    : IEntityTypeConfiguration<InventoryItem>, IEntityTypeConfiguration<InventoryTransaction>
{
    public const string TransactionVariantKey = "FK_InventoryTransactions_ProductVariants_ProductVariantId";

    public void Configure(EntityTypeBuilder<InventoryItem> builder)
    {
        builder.ToTable("Inventories", table =>
        {
            // The last line of defence: whatever the code does, nothing is sold twice.
            table.HasCheckConstraint("CK_Inventories_Reserved", "[ReservedQuantity] BETWEEN 0 AND [OnHandQuantity]");
            table.HasCheckConstraint("CK_Inventories_LowStockThreshold", "[LowStockThreshold] >= 0");
        });
        builder.HasKey(item => item.ProductVariantId);
        builder.HasOne<ProductVariant>().WithOne(variant => variant.Stock)
            .HasForeignKey<InventoryItem>(item => item.ProductVariantId);
    }

    public void Configure(EntityTypeBuilder<InventoryTransaction> builder)
    {
        builder.ToTable("InventoryTransactions", table =>
            table.HasCheckConstraint("CK_InventoryTransactions_Quantity", "[Quantity] > 0"));
        builder.Property(transaction => transaction.Type)
            .HasColumnName("TransactionType").HasConversion<string>().HasMaxLength(50).IsUnicode(false);
        builder.Property(transaction => transaction.ReferenceType)
            .HasConversion<string>().HasMaxLength(50).IsUnicode(false);
        builder.Property(transaction => transaction.Reason).HasMaxLength(InventoryRules.ReasonMaxLength);
        builder.HasIndex(transaction => new { transaction.ReferenceType, transaction.ReferenceId });

        // What has a history can be deactivated, but not deleted.
        builder.HasOne<ProductVariant>().WithMany()
            .HasForeignKey(transaction => transaction.ProductVariantId)
            .HasConstraintName(TransactionVariantKey)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(transaction => transaction.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
