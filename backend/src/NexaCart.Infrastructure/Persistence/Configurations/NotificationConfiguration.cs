using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Domain.Notifications;
using NexaCart.Domain.Orders;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.Property(notification => notification.Type).HasConversion<string>().HasMaxLength(30).IsUnicode(false);

        // Every page of the store shows how many are unread.
        builder.HasIndex(notification => new { notification.UserId, notification.ReadAt });
        // For the emails that have to be sent, which are few.
        builder.HasIndex(notification => notification.EmailDueAt).HasFilter("[EmailDueAt] IS NOT NULL");

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(notification => notification.UserId);
        builder.HasOne<Order>().WithMany().HasForeignKey(notification => notification.OrderId);
    }
}
