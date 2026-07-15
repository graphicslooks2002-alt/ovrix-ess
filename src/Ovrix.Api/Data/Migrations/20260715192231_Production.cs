using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ovrix.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Production : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "MakeToStock",
                table: "Items",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ProductionOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Number = table.Column<string>(type: "TEXT", nullable: false),
                    ItemId = table.Column<Guid>(type: "TEXT", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BranchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    PlannedQty = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    RecipeVersion = table.Column<int>(type: "INTEGER", nullable: true),
                    StandardUnitCost = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    PlannedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReleasedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ActualOutputQty = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    ActualWastageQty = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    LabourMinutes = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    Line = table.Column<string>(type: "TEXT", nullable: true),
                    Shift = table.Column<string>(type: "TEXT", nullable: true),
                    Quality = table.Column<int>(type: "INTEGER", nullable: false),
                    VarianceReason = table.Column<string>(type: "TEXT", nullable: true),
                    BatchNo = table.Column<string>(type: "TEXT", nullable: true),
                    ManufactureDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ExpiryDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    WipCost = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    ActualUnitCost = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    YieldPct = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    CostVariance = table.Column<decimal>(type: "TEXT", precision: 18, scale: 4, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedBy = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductionOrders_Items_ItemId",
                        column: x => x.ItemId,
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionOrders_ItemId",
                table: "ProductionOrders",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionOrders_Number",
                table: "ProductionOrders",
                column: "Number",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductionOrders");

            migrationBuilder.DropColumn(
                name: "MakeToStock",
                table: "Items");
        }
    }
}
