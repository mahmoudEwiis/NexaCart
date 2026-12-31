using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexaCart.Domain.Shipping;

namespace NexaCart.Infrastructure.Persistence.Configurations;

internal sealed class GovernorateConfiguration : IEntityTypeConfiguration<Governorate>
{
    public void Configure(EntityTypeBuilder<Governorate> builder)
    {
        builder.ToTable("Governorates");
        builder.Property(governorate => governorate.Id).ValueGeneratedNever();
        builder.Property(governorate => governorate.NameEn).HasMaxLength(Governorate.NameMaxLength);
        builder.Property(governorate => governorate.NameAr).HasMaxLength(Governorate.NameMaxLength);

        // Addresses refer to these ids, so never reuse or renumber them. The most populated areas come first.
        builder.HasData(
            Create(1, "Cairo", "القاهرة"),
            Create(2, "Giza", "الجيزة"),
            Create(3, "Alexandria", "الإسكندرية"),
            Create(4, "Qalyubia", "القليوبية"),
            Create(5, "Sharqia", "الشرقية"),
            Create(6, "Dakahlia", "الدقهلية"),
            Create(7, "Gharbia", "الغربية"),
            Create(8, "Monufia", "المنوفية"),
            Create(9, "Beheira", "البحيرة"),
            Create(10, "Kafr El Sheikh", "كفر الشيخ"),
            Create(11, "Damietta", "دمياط"),
            Create(12, "Port Said", "بورسعيد"),
            Create(13, "Ismailia", "الإسماعيلية"),
            Create(14, "Suez", "السويس"),
            Create(15, "Fayoum", "الفيوم"),
            Create(16, "Beni Suef", "بني سويف"),
            Create(17, "Minya", "المنيا"),
            Create(18, "Asyut", "أسيوط"),
            Create(19, "Sohag", "سوهاج"),
            Create(20, "Qena", "قنا"),
            Create(21, "Luxor", "الأقصر"),
            Create(22, "Aswan", "أسوان"),
            Create(23, "Red Sea", "البحر الأحمر"),
            Create(24, "New Valley", "الوادي الجديد"),
            Create(25, "Matrouh", "مطروح"),
            Create(26, "North Sinai", "شمال سيناء"),
            Create(27, "South Sinai", "جنوب سيناء"));
    }

    private static Governorate Create(int id, string nameEn, string nameAr) =>
        new() { Id = id, NameEn = nameEn, NameAr = nameAr };
}
