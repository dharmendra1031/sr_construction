using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114000400_AddOpeningStock")]
public partial class AddOpeningStock : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "OpeningStockEntries",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SiteId = table.Column<int>(type: "int", nullable: false),
                MaterialId = table.Column<int>(type: "int", nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18,
                    scale: 3, nullable: false),
                UnitCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18,
                    scale: 2, nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OpeningStockEntries", x => x.Id);
                table.CheckConstraint("CK_OpeningStock_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Quantity] AS decimal(18,3)) <= 1000000");
                table.CheckConstraint("CK_OpeningStock_UnitCost",
                    "CAST([UnitCost] AS decimal(18,2)) >= 0 AND CAST([UnitCost] AS decimal(18,2)) <= 1000000");
                table.ForeignKey("FK_OpeningStockEntries_Sites_SiteId",
                    x => x.SiteId, "Sites", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_OpeningStockEntries_Materials_MaterialId",
                    x => x.MaterialId, "Materials", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_OpeningStockEntries_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OpeningStockEntries_SiteId_MaterialId",
            table: "OpeningStockEntries",
            columns: new[] { "SiteId", "MaterialId" }, unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_OpeningStockEntries_MaterialId",
            table: "OpeningStockEntries", column: "MaterialId");
        migrationBuilder.CreateIndex(
            name: "IX_OpeningStockEntries_PostedByUserId",
            table: "OpeningStockEntries", column: "PostedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("OpeningStockEntries");
    }
}
