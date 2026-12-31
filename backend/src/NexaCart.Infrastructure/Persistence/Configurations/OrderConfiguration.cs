using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Application.Catalog;
using NexaCart.Application.Coupons;
using NexaCart.Application.Orders;
using NexaCart.Application.Shipping;
using NexaCart.Application.Users;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Shipping;
using NexaCart.Infrastructure.Identity;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration
    : IEntityTypeConfiguration<Order>, IEntityTypeConfiguration<OrderItem>, IEntityTypeConfiguration<OrderStatusChange>
{
    public const string NumberIndex = "IX_Orders_Number";

    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders", table => table.HasCheckConstraint(
            "CK_Orders_GrandTotal",
            "[GrandTotal] = [Subtotal] - [DiscountTotal] + [ShippingFee] AND [ShippingFee] >= 0 "
            + "AND [DiscountTotal] >= 0 AND [DiscountTotal] <= [Subtotal]"));
        builder.Property(order => order.CouponCode).HasMaxLength(CouponRules.CodeMaxLength).IsUnicode(false);
        builder.Property(order => order.Number).HasMaxLength(20).IsUnicode(false);
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(order => order.PaymentMethod).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(order => order.RowVersion).IsRowVersion();

        builder.HasIndex(order => order.Number).HasDatabaseName(NumberIndex).IsUnique();
        // The last line of defence against placing an order twice.
        builder.HasIndex(order => new { order.UserId, order.IdempotencyKey }).IsUnique();
        builder.HasIndex(order => order.UserId);
        builder.HasIndex(order => order.Status);
        builder.HasIndex(order => order.CreatedAt);
        // For the orders that have to be paid soon, which are few.
        builder.HasIndex(order => order.ReservationExpiresAt)
            .HasFilter($"[Status] = '{nameof(OrderStatus.Pending)}' AND [ReservationExpiresAt] IS NOT NULL");

        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(order => order.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(order => order.Items).WithOne().HasForeignKey(item => item.OrderId);
        builder.HasMany(order => order.History).WithOne().HasForeignKey(change => change.OrderId);
        builder.OwnsOne(order => order.Address, address =>
        {
            address.ToTable("OrderAddresses");
            address.WithOwner().HasForeignKey("OrderId");
            address.Property(copy => copy.RecipientName).HasMaxLength(UserRules.FullNameMaxLength);
            address.Property(copy => copy.PhoneNumber).HasMaxLength(20);
            address.Property(copy => copy.GovernorateName).HasMaxLength(Governorate.NameMaxLength);
            address.Property(copy => copy.GovernorateNameAr).HasMaxLength(Governorate.NameMaxLength);
            address.Property(copy => copy.City).HasMaxLength(AddressRules.CityMaxLength);
            address.Property(copy => copy.Street).HasMaxLength(AddressRules.StreetMaxLength);
            address.Property(copy => copy.BuildingNumber).HasMaxLength(AddressRules.BuildingNumberMaxLength);
            address.Property(copy => copy.AdditionalDetails).HasMaxLength(AddressRules.AdditionalDetailsMaxLength);
        });
        builder.Navigation(order => order.Address).IsRequired();
        builder.OwnsOne(order => order.Shipment, shipment =>
        {
            shipment.Property(details => details.CarrierName).HasMaxLength(OrderRules.CarrierNameMaxLength);
            shipment.Property(details => details.TrackingNumber).HasMaxLength(OrderRules.TrackingNumberMaxLength);
        });
    }

    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems", table =>
            table.HasCheckConstraint("CK_OrderItems_Quantity", "[Quantity] > 0"));
        builder.Property(item => item.Sku).HasMaxLength(ProductRules.SkuMaxLength).IsUnicode(false);
        builder.Property(item => item.ProductName).HasMaxLength(ProductRules.NameMaxLength);
        builder.Property(item => item.ProductNameAr).HasMaxLength(ProductRules.NameMaxLength);
        builder.Property(item => item.VariantDescription).HasMaxLength(OrderRules.VariantDescriptionMaxLength);
        builder.Property(item => item.VariantDescriptionAr).HasMaxLength(OrderRules.VariantDescriptionMaxLength);
        builder.HasOne<ProductVariant>().WithMany()
            .HasForeignKey(item => item.ProductVariantId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<OrderStatusChange> builder)
    {
        builder.ToTable("OrderStatusHistory");
        builder.Property(change => change.OldStatus).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(change => change.NewStatus).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
        builder.Property(change => change.Note).HasMaxLength(OrderRules.NoteMaxLength);
        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(change => change.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
