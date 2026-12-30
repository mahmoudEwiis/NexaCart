using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NexaCart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPermissionsAndAuditLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    Action = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    EntityName = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    EntityId = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditLogs_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    Permission = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => new { x.RoleId, x.Permission });
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "Permission", "RoleId" },
                values: new object[,]
                {
                    { "brands.manage", 2 },
                    { "categories.manage", 2 },
                    { "coupons.manage", 2 },
                    { "customers.manage", 2 },
                    { "customers.read", 2 },
                    { "dashboard.read", 2 },
                    { "inventory.adjust", 2 },
                    { "inventory.read", 2 },
                    { "orders.read", 2 },
                    { "orders.update-status", 2 },
                    { "payments.refund", 2 },
                    { "products.create", 2 },
                    { "products.delete", 2 },
                    { "products.read", 2 },
                    { "products.update", 2 },
                    { "reports.inventory", 2 },
                    { "reports.products", 2 },
                    { "reports.sales", 2 },
                    { "returns.manage", 2 },
                    { "reviews.manage", 2 },
                    { "settings.manage", 2 },
                    { "users.read", 2 },
                    { "brands.manage", 3 },
                    { "categories.manage", 3 },
                    { "dashboard.read", 3 },
                    { "products.create", 3 },
                    { "products.delete", 3 },
                    { "products.read", 3 },
                    { "products.update", 3 },
                    { "reports.products", 3 },
                    { "customers.read", 4 },
                    { "dashboard.read", 4 },
                    { "orders.read", 4 },
                    { "orders.update-status", 4 },
                    { "reports.sales", 4 },
                    { "returns.manage", 4 },
                    { "dashboard.read", 5 },
                    { "inventory.adjust", 5 },
                    { "inventory.read", 5 },
                    { "products.read", 5 },
                    { "reports.inventory", 5 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityName_EntityId",
                table: "AuditLogs",
                columns: new[] { "EntityName", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId",
                table: "AuditLogs",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "RolePermissions");
        }
    }
}
