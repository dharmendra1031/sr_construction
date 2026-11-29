using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261129000300_EnableWarehousePurchases")]
public sealed class EnableWarehousePurchases : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_PurchaseInvoices_Sites_SiteId", "PurchaseInvoices");
        migrationBuilder.DropIndex("IX_PurchaseInvoices_SiteId", "PurchaseInvoices");
        migrationBuilder.AlterColumn<int>("SiteId", "PurchaseInvoices", type: "int", nullable: true,
            oldClrType: typeof(int), oldType: "int");
        migrationBuilder.AddColumn<int>("WarehouseId", "PurchaseInvoices", type: "int", nullable: true);
        migrationBuilder.CreateIndex("IX_PurchaseInvoices_SiteId", "PurchaseInvoices", "SiteId");
        migrationBuilder.CreateIndex("IX_PurchaseInvoices_WarehouseId", "PurchaseInvoices", "WarehouseId");
        migrationBuilder.AddForeignKey("FK_PurchaseInvoices_Sites_SiteId", "PurchaseInvoices", "SiteId",
            "Sites", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddForeignKey("FK_PurchaseInvoices_Warehouses_WarehouseId", "PurchaseInvoices", "WarehouseId",
            "Warehouses", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddCheckConstraint("CK_PurchaseInvoices_Location", "PurchaseInvoices", "([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL)");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM PurchaseInvoices WHERE WarehouseId IS NOT NULL) THROW 51013, 'Warehouse purchases must be preserved before rollback.', 1;");
        migrationBuilder.DropCheckConstraint("CK_PurchaseInvoices_Location", "PurchaseInvoices");
        migrationBuilder.DropForeignKey("FK_PurchaseInvoices_Warehouses_WarehouseId", "PurchaseInvoices");
        migrationBuilder.DropForeignKey("FK_PurchaseInvoices_Sites_SiteId", "PurchaseInvoices");
        migrationBuilder.DropIndex("IX_PurchaseInvoices_WarehouseId", "PurchaseInvoices");
        migrationBuilder.DropIndex("IX_PurchaseInvoices_SiteId", "PurchaseInvoices");
        migrationBuilder.DropColumn("WarehouseId", "PurchaseInvoices");
        migrationBuilder.AlterColumn<int>("SiteId", "PurchaseInvoices", type: "int", nullable: false,
            oldClrType: typeof(int), oldType: "int", oldNullable: true);
        migrationBuilder.CreateIndex("IX_PurchaseInvoices_SiteId", "PurchaseInvoices", "SiteId");
        migrationBuilder.AddForeignKey("FK_PurchaseInvoices_Sites_SiteId", "PurchaseInvoices", "SiteId",
            "Sites", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }
}
