using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Payments;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Domain.Returns;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", table =>
        {
            table.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0");
            // The last line of defence against giving back more than was paid.
            table.HasCheckConstraint("CK_Payments_RefundedAmount", "[RefundedAmount] BETWEEN 0 AND [Amount]");
        });
        builder.Property(payment => payment.Provider).HasMaxLength(PaymentRules.ProviderMaxLength).IsUnicode(false);
        builder.Property(payment => payment.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false);
        builder.Property(payment => payment.Status).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(payment => payment.ProviderReference)
            .HasMaxLength(PaymentRules.ProviderReferenceMaxLength).IsUnicode(false);
        builder.Property(payment => payment.TransactionReference)
            .HasMaxLength(PaymentRules.ProviderReferenceMaxLength).IsUnicode(false);
        builder.Property(payment => payment.CheckoutUrl).HasMaxLength(PaymentRules.CheckoutUrlMaxLength);

        builder.HasIndex(payment => payment.Reference).IsUnique();
        // Filtered by itself, because the reference can be null.
        builder.HasIndex(payment => new { payment.Provider, payment.ProviderReference }).IsUnique();
        // The last line of defence against paying an order twice.
        builder.HasIndex(payment => payment.OrderId, "IX_Payments_OrderId_Pending")
            .IsUnique()
            .HasFilter($"[Status] = '{nameof(PaymentStatus.Pending)}'");
        builder.HasIndex(payment => payment.OrderId);
        builder.HasIndex(payment => payment.PaidAt);

        builder.HasOne<Order>().WithMany()
            .HasForeignKey(payment => payment.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("Refunds", table => table.HasCheckConstraint("CK_Refunds_Amount", "[Amount] > 0"));
        builder.Property(refund => refund.Reason).HasMaxLength(PaymentRules.RefundReasonMaxLength);
        builder.Property(refund => refund.Status).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(refund => refund.ProviderReference)
            .HasMaxLength(PaymentRules.ProviderReferenceMaxLength).IsUnicode(false);

        builder.HasIndex(refund => refund.Reference).IsUnique();
        builder.HasIndex(refund => refund.CreatedAt);
        // For the ones without an answer, which are few.
        builder.HasIndex(refund => refund.LastTriedAt)
            .HasFilter($"[Status] = '{nameof(RefundStatus.Pending)}'");

        builder.HasOne<Payment>().WithMany()
            .HasForeignKey(refund => refund.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReturnRequest>().WithMany()
            .HasForeignKey(refund => refund.ReturnRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(refund => refund.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PaymentEventConfiguration : IEntityTypeConfiguration<PaymentEvent>
{
    public void Configure(EntityTypeBuilder<PaymentEvent> builder)
    {
        builder.ToTable("PaymentEvents");
        builder.Property(stored => stored.Provider).HasMaxLength(PaymentRules.ProviderMaxLength).IsUnicode(false);
        builder.Property(stored => stored.ProviderEventId).HasMaxLength(PaymentRules.EventIdMaxLength).IsUnicode(false);
        builder.Property(stored => stored.Outcome).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(stored => stored.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false);
        builder.Property(stored => stored.TransactionReference)
            .HasMaxLength(PaymentRules.ProviderReferenceMaxLength).IsUnicode(false);

        // The last line of defence against doing what a message says twice.
        builder.HasIndex(stored => new { stored.Provider, stored.ProviderEventId }).IsUnique();
        builder.HasOne<Payment>().WithMany()
            .HasForeignKey(stored => stored.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
