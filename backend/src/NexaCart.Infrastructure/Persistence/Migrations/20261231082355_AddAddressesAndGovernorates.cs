using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NexaCart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAddressesAndGovernorates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Governorates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Governorates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Addresses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    RecipientName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PhoneNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    GovernorateId = table.Column<int>(type: "int", nullable: false),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Street = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BuildingNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AdditionalDetails = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Addresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Addresses_Governorates_GovernorateId",
                        column: x => x.GovernorateId,
                        principalTable: "Governorates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Addresses_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Governorates",
                columns: new[] { "Id", "NameAr", "NameEn" },
                values: new object[,]
                {
                    { 1, "القاهرة", "Cairo" },
                    { 2, "الجيزة", "Giza" },
                    { 3, "الإسكندرية", "Alexandria" },
                    { 4, "القليوبية", "Qalyubia" },
                    { 5, "الشرقية", "Sharqia" },
                    { 6, "الدقهلية", "Dakahlia" },
                    { 7, "الغربية", "Gharbia" },
                    { 8, "المنوفية", "Monufia" },
                    { 9, "البحيرة", "Beheira" },
                    { 10, "كفر الشيخ", "Kafr El Sheikh" },
                    { 11, "دمياط", "Damietta" },
                    { 12, "بورسعيد", "Port Said" },
                    { 13, "الإسماعيلية", "Ismailia" },
                    { 14, "السويس", "Suez" },
                    { 15, "الفيوم", "Fayoum" },
                    { 16, "بني سويف", "Beni Suef" },
                    { 17, "المنيا", "Minya" },
                    { 18, "أسيوط", "Asyut" },
                    { 19, "سوهاج", "Sohag" },
                    { 20, "قنا", "Qena" },
                    { 21, "الأقصر", "Luxor" },
                    { 22, "أسوان", "Aswan" },
                    { 23, "البحر الأحمر", "Red Sea" },
                    { 24, "الوادي الجديد", "New Valley" },
                    { 25, "مطروح", "Matrouh" },
                    { 26, "شمال سيناء", "North Sinai" },
                    { 27, "جنوب سيناء", "South Sinai" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Addresses_GovernorateId",
                table: "Addresses",
                column: "GovernorateId");

            migrationBuilder.CreateIndex(
                name: "IX_Addresses_OneDefaultPerUser",
                table: "Addresses",
                column: "UserId",
                unique: true,
                filter: "[IsDefault] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Addresses_UserId",
                table: "Addresses",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Addresses");

            migrationBuilder.DropTable(
                name: "Governorates");
        }
    }
}
