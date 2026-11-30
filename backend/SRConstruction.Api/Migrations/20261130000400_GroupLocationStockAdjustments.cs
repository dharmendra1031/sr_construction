using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261130000400_GroupLocationStockAdjustments")]
public sealed class GroupLocationStockAdjustments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_StockMovements_Sites_SiteId", "StockMovements");
        migrationBuilder.DropIndex("IX_StockMovements_SiteId_MaterialId_Id", "StockMovements");
        migrationBuilder.AlterColumn<int>("SiteId", "StockMovements", type: "int", nullable: true, oldClrType: typeof(int), oldType: "int");
        migrationBuilder.CreateIndex("IX_StockMovements_SiteId_MaterialId_Id", "StockMovements", new[] { "SiteId", "MaterialId", "Id" });
        migrationBuilder.AddForeignKey("FK_StockMovements_Sites_SiteId", "StockMovements", "SiteId", "Sites", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddColumn<int>("WarehouseId", "StockMovements", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>("AdjustmentVoucherId", "StockMovements", type: "int", nullable: true);
        migrationBuilder.AddColumn<Guid>("AdjustmentRequestId", "StockMovements", type: "uniqueidentifier", nullable: true);
        migrationBuilder.CreateIndex("IX_StockMovements_WarehouseId_MaterialId_Id", "StockMovements", new[] { "WarehouseId", "MaterialId", "Id" });
        migrationBuilder.CreateIndex("IX_StockMovements_AdjustmentVoucherId_MaterialId", "StockMovements", new[] { "AdjustmentVoucherId", "MaterialId" }, unique: true, filter: "[AdjustmentVoucherId] IS NOT NULL");
        migrationBuilder.CreateIndex("IX_StockMovements_AdjustmentRequestId", "StockMovements", "AdjustmentRequestId", unique: true, filter: "[AdjustmentRequestId] IS NOT NULL");
        migrationBuilder.AddForeignKey("FK_StockMovements_Warehouses_WarehouseId", "StockMovements", "WarehouseId", "Warehouses", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddForeignKey("FK_StockMovements_StockMovements_AdjustmentVoucherId", "StockMovements", "AdjustmentVoucherId", "StockMovements", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddCheckConstraint("CK_StockMovements_Location", "StockMovements", "([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL AND [Kind] = 1)");
        migrationBuilder.AddCheckConstraint("CK_StockMovements_AdjustmentVoucher", "StockMovements", "([AdjustmentVoucherId] IS NULL OR ([Kind] = 1 AND [AdjustmentVoucherId] <> [Id] AND [AdjustmentRequestId] IS NULL)) AND ([AdjustmentRequestId] IS NULL OR [Kind] = 1)");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM StockMovements WHERE WarehouseId IS NOT NULL OR AdjustmentVoucherId IS NOT NULL OR AdjustmentRequestId IS NOT NULL) THROW 51020, 'Preserve location adjustments before rollback.', 1;");
        migrationBuilder.DropCheckConstraint("CK_StockMovements_Location", "StockMovements");
        migrationBuilder.DropCheckConstraint("CK_StockMovements_AdjustmentVoucher", "StockMovements");
        migrationBuilder.DropForeignKey("FK_StockMovements_Warehouses_WarehouseId", "StockMovements");
        migrationBuilder.DropForeignKey("FK_StockMovements_StockMovements_AdjustmentVoucherId", "StockMovements");
        migrationBuilder.DropIndex("IX_StockMovements_WarehouseId_MaterialId_Id", "StockMovements");
        migrationBuilder.DropIndex("IX_StockMovements_AdjustmentVoucherId_MaterialId", "StockMovements");
        migrationBuilder.DropIndex("IX_StockMovements_AdjustmentRequestId", "StockMovements");
        migrationBuilder.DropColumn("WarehouseId", "StockMovements");
        migrationBuilder.DropColumn("AdjustmentVoucherId", "StockMovements");
        migrationBuilder.DropColumn("AdjustmentRequestId", "StockMovements");
        migrationBuilder.DropForeignKey("FK_StockMovements_Sites_SiteId", "StockMovements");
        migrationBuilder.DropIndex("IX_StockMovements_SiteId_MaterialId_Id", "StockMovements");
        migrationBuilder.AlterColumn<int>("SiteId", "StockMovements", type: "int", nullable: false, oldClrType: typeof(int), oldType: "int", oldNullable: true);
        migrationBuilder.CreateIndex("IX_StockMovements_SiteId_MaterialId_Id", "StockMovements", new[] { "SiteId", "MaterialId", "Id" });
        migrationBuilder.AddForeignKey("FK_StockMovements_Sites_SiteId", "StockMovements", "SiteId", "Sites", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }
}
