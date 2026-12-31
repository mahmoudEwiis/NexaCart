using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexaCart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSettingsAndShippingRates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ShippingRates",
                columns: table => new
                {
                    GovernorateId = table.Column<int>(type: "int", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShippingRates", x => x.GovernorateId);
                    table.CheckConstraint("CK_ShippingRates_Price", "[Price] >= 0");
                    table.ForeignKey(
                        name: "FK_ShippingRates_Governorates_GovernorateId",
                        column: x => x.GovernorateId,
                        principalTable: "Governorates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StoreSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    TaxRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    FreeShippingThreshold = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PaymentWindowMinutes = table.Column<int>(type: "int", nullable: false),
                    ReturnWindowDays = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreSettings", x => x.Id);
                    table.CheckConstraint("CK_StoreSettings_Single", "[Id] = 1");
                });

            migrationBuilder.InsertData(
                table: "StoreSettings",
                columns: new[] { "Id", "FreeShippingThreshold", "PaymentWindowMinutes", "ReturnWindowDays", "TaxRate" },
                values: new object[] { 1, null, 30, 14, 14m });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ShippingRates");

            migrationBuilder.DropTable(
                name: "StoreSettings");
        }
    }
}
