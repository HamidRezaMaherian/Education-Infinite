using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Edu_Infinite.Order.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OrderCheckoutRequestId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CheckoutRequestId",
                table: "Orders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CheckoutBuyerKey_CheckoutRequestId",
                table: "Orders",
                columns: new[] { "CheckoutBuyerKey", "CheckoutRequestId" },
                unique: true,
                filter: "[CheckoutBuyerKey] IS NOT NULL AND [CheckoutRequestId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_CheckoutBuyerKey_CheckoutRequestId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CheckoutRequestId",
                table: "Orders");
        }
    }
}
