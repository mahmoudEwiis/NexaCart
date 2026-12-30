using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Infrastructure.Auditing;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("AuditLogs");
        builder.Property(entry => entry.Action).HasMaxLength(50).IsUnicode(false);
        builder.Property(entry => entry.EntityName).HasMaxLength(50).IsUnicode(false);
        builder.Property(entry => entry.EntityId).HasMaxLength(50).IsUnicode(false);
        builder.HasIndex(entry => new { entry.EntityName, entry.EntityId });

        // A user with a history can be disabled, but not deleted.
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(entry => entry.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
