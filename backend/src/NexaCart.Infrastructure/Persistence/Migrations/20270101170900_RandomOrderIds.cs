using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexaCart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RandomOrderIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Until now, the numbers also said which item of an order comes first.
            migrationBuilder.AddColumn<int>(
                name: "Position", table: "OrderItems", type: "int", nullable: false, defaultValue: 0);
            // In a string, because SQL Server reads a script before the column is there.
            migrationBuilder.Sql("""
                EXEC (N'
                    WITH items AS (
                        SELECT [Position], ROW_NUMBER() OVER (PARTITION BY [OrderId] ORDER BY [Id]) AS Place
                        FROM [OrderItems])
                    UPDATE items SET [Position] = Place;');
                """);

            migrationBuilder.UseRandomIds(
                "Orders",
                "OrderItems",
                "OrderStatusHistory",
                "Payments",
                "PaymentEvents",
                "Refunds",
                "ReturnRequests",
                "ReturnItems",
                "ProductReviews",
                "Coupons",
                "CouponUsages",
                "Notifications");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("The numbers are gone. Bring back a backup instead.");
    }
}
