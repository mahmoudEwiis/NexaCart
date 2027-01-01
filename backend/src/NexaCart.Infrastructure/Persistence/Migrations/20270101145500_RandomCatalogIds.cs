using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexaCart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RandomCatalogIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.UseRandomIds(
            "Brands", "Categories", "ProductAttributes", "Products", "ProductVariants", "ProductImages");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("The numbers are gone. Bring back a backup instead.");
    }
}
