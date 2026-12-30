using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    private const int Sha256HexLength = 64;

    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.ToTable("UserSessions");
        builder.Property(session => session.Id).ValueGeneratedNever();
        builder.Property(session => session.TokenHash).HasMaxLength(Sha256HexLength).IsUnicode(false);
        builder.Property(session => session.PreviousTokenHash).HasMaxLength(Sha256HexLength).IsUnicode(false);
        builder.Property(session => session.UserAgent).HasMaxLength(UserSession.UserAgentMaxLength);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(session => session.UserId);
    }
}
