using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Domain.Shipping;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class ShippingRateConfiguration : IEntityTypeConfiguration<ShippingRate>
{
    public void Configure(EntityTypeBuilder<ShippingRate> builder)
    {
        builder.ToTable("ShippingRates", table =>
            table.HasCheckConstraint("CK_ShippingRates_Price", "[Price] >= 0"));
        builder.HasKey(rate => rate.GovernorateId);
        builder.HasOne(rate => rate.Governorate).WithOne()
            .HasForeignKey<ShippingRate>(rate => rate.GovernorateId);
    }
}
