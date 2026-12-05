using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PijacaUDzepu.API.Migrations
{
    /// <inheritdoc />
    public partial class AddReadyAtAndRatingVendor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderRatings_Orders_OrderId",
                table: "OrderRatings");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReadyAt",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "OrderId",
                table: "OrderRatings",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<int>(
                name: "VendorId",
                table: "OrderRatings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Postojeće ocene dobijaju prodavca iz svoje porudžbine (ocena ostaje i posle arhive porudžbine)
            migrationBuilder.Sql("""UPDATE "OrderRatings" r SET "VendorId" = o."VendorId" FROM "Orders" o WHERE r."OrderId" = o."Id";""");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRatings_VendorId",
                table: "OrderRatings",
                column: "VendorId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderRatings_Orders_OrderId",
                table: "OrderRatings",
                column: "OrderId",
                principalTable: "Orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderRatings_Orders_OrderId",
                table: "OrderRatings");

            migrationBuilder.DropIndex(
                name: "IX_OrderRatings_VendorId",
                table: "OrderRatings");

            migrationBuilder.DropColumn(
                name: "ReadyAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "VendorId",
                table: "OrderRatings");

            migrationBuilder.AlterColumn<int>(
                name: "OrderId",
                table: "OrderRatings",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderRatings_Orders_OrderId",
                table: "OrderRatings",
                column: "OrderId",
                principalTable: "Orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
