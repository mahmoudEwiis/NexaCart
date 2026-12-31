using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Returns;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Returns;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class ReturnConfiguration
    : IEntityTypeConfiguration<ReturnRequest>, IEntityTypeConfiguration<ReturnItem>
{
    public void Configure(EntityTypeBuilder<ReturnRequest> builder)
    {
        builder.ToTable("ReturnRequests");
        builder.Property(request => request.Status).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(request => request.Reason).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(request => request.Comment).HasMaxLength(ReturnRules.CommentMaxLength);
        builder.Property(request => request.Answer).HasMaxLength(ReturnRules.AnswerMaxLength);
        builder.Property(request => request.RowVersion).IsRowVersion();

        builder.HasIndex(request => request.OrderId);
        builder.HasIndex(request => request.Status);
        // The last line of defence against returning the same pieces twice.
        builder.HasIndex(request => request.OrderId, "IX_ReturnRequests_OrderId_Open")
            .IsUnique()
            .HasFilter($"[Status] IN ('{nameof(ReturnStatus.Requested)}', '{nameof(ReturnStatus.Approved)}')");

        builder.HasOne<Order>().WithMany()
            .HasForeignKey(request => request.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(request => request.Items).WithOne().HasForeignKey(item => item.ReturnRequestId);
    }

    public void Configure(EntityTypeBuilder<ReturnItem> builder)
    {
        builder.ToTable("ReturnItems", table => table.HasCheckConstraint(
            "CK_ReturnItems_Quantity", "[Quantity] > 0 AND [RestockedQuantity] BETWEEN 0 AND [Quantity]"));
        builder.HasOne<OrderItem>().WithMany()
            .HasForeignKey(item => item.OrderItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
