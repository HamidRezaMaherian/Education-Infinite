using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Edu_Infinite.Order.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OrderColumnNamesChanged : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "PaymentId",
                table: "Orders",
                newName: "PaymentTrackingNumber");

            migrationBuilder.AddColumn<string>(
                name: "UserName",
                table: "Orders",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UserName",
                table: "Orders");

            migrationBuilder.RenameColumn(
                name: "PaymentTrackingNumber",
                table: "Orders",
                newName: "PaymentId");
        }
    }
}
