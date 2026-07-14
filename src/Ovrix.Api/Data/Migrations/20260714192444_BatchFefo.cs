using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ovrix.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class BatchFefo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BatchNo",
                table: "StockMovements",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiryDate",
                table: "StockMovements",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BatchNo",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "ExpiryDate",
                table: "StockMovements");
        }
    }
}
