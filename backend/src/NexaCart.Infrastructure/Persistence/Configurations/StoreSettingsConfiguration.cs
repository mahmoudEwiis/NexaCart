using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Domain.Settings;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
{
    public void Configure(EntityTypeBuilder<StoreSettings> builder)
    {
        builder.ToTable("StoreSettings", table =>
            table.HasCheckConstraint("CK_StoreSettings_Single", $"[Id] = {StoreSettings.SingleId}"));
        builder.Property(settings => settings.Id).ValueGeneratedNever();
        builder.Property(settings => settings.TaxRate).HasPrecision(5, 2);

        // Only what a new store starts with. Changing it here would overwrite what the employees chose.
        builder.HasData(new StoreSettings { TaxRate = 14, PaymentWindowMinutes = 30, ReturnWindowDays = 14 });
    }
}
