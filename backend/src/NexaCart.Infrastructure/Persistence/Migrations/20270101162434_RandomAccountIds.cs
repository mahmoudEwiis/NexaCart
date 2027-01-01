using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NexaCart.Infrastructure.Persistence.Configurations;

#nullable disable

namespace NexaCart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RandomAccountIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.UseRandomIds(
            ["Users", "Roles", "Addresses", "Carts", "CartItems"],
            known:
            [
                ("Roles", 1, RoleIds.SuperAdmin),
                ("Roles", 2, RoleIds.StoreManager),
                ("Roles", 3, RoleIds.ProductManager),
                ("Roles", 4, RoleIds.OrderManager),
                ("Roles", 5, RoleIds.InventoryManager),
                ("Roles", 6, RoleIds.Customer)
            ]);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("The numbers are gone. Bring back a backup instead.");
    }
}
