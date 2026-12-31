using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Shipping;
using NexaCart.Application.Users;
using NexaCart.Domain.Shipping;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.ToTable("Addresses");
        builder.Property(address => address.RecipientName).HasMaxLength(UserRules.FullNameMaxLength);
        builder.Property(address => address.PhoneNumber).HasMaxLength(20);
        builder.Property(address => address.City).HasMaxLength(AddressRules.CityMaxLength);
        builder.Property(address => address.Street).HasMaxLength(AddressRules.StreetMaxLength);
        builder.Property(address => address.BuildingNumber).HasMaxLength(AddressRules.BuildingNumberMaxLength);
        builder.Property(address => address.AdditionalDetails).HasMaxLength(AddressRules.AdditionalDetailsMaxLength);

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(address => address.UserId);
        builder.HasOne(address => address.Governorate).WithMany()
            .HasForeignKey(address => address.GovernorateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(address => address.UserId);
        builder.HasIndex(address => address.UserId, "IX_Addresses_OneDefaultPerUser")
            .IsUnique()
            .HasFilter("[IsDefault] = 1");
    }
}
