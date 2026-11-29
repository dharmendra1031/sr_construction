using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261129000200_EnableWarehouseOpeningStock")]
public sealed class EnableWarehouseOpeningStock : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_OpeningStockEntries_SiteId_MaterialId", "OpeningStockEntries");
        migrationBuilder.AlterColumn<int>("SiteId", "OpeningStockEntries", type: "int", nullable: true,
            oldClrType: typeof(int), oldType: "int");
        migrationBuilder.AddColumn<int>("WarehouseId", "OpeningStockEntries", type: "int", nullable: true);
        migrationBuilder.AddForeignKey("FK_OpeningStockEntries_Warehouses_WarehouseId", "OpeningStockEntries",
            "WarehouseId", "Warehouses", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddCheckConstraint("CK_OpeningStock_Location", "OpeningStockEntries",
            "([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL)");
        migrationBuilder.CreateIndex("IX_OpeningStockEntries_SiteId_MaterialId", "OpeningStockEntries",
            new[] { "SiteId", "MaterialId" }, unique: true, filter: "[SiteId] IS NOT NULL");
        migrationBuilder.CreateIndex("IX_OpeningStockEntries_WarehouseId_MaterialId", "OpeningStockEntries",
            new[] { "WarehouseId", "MaterialId" }, unique: true, filter: "[WarehouseId] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM OpeningStockEntries WHERE WarehouseId IS NOT NULL) THROW 51012, 'Warehouse stock must be preserved before rollback.', 1;");
        migrationBuilder.DropCheckConstraint("CK_OpeningStock_Location", "OpeningStockEntries");
        migrationBuilder.DropForeignKey("FK_OpeningStockEntries_Warehouses_WarehouseId", "OpeningStockEntries");
        migrationBuilder.DropIndex("IX_OpeningStockEntries_WarehouseId_MaterialId", "OpeningStockEntries");
        migrationBuilder.DropIndex("IX_OpeningStockEntries_SiteId_MaterialId", "OpeningStockEntries");
        migrationBuilder.DropColumn("WarehouseId", "OpeningStockEntries");
        migrationBuilder.AlterColumn<int>("SiteId", "OpeningStockEntries", type: "int", nullable: false,
            oldClrType: typeof(int), oldType: "int", oldNullable: true);
        migrationBuilder.CreateIndex("IX_OpeningStockEntries_SiteId_MaterialId", "OpeningStockEntries",
            new[] { "SiteId", "MaterialId" }, unique: true);
    }
}
