using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261130000200_GroupPurchaseReturnVouchers")]
public sealed class GroupPurchaseReturnVouchers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("VoucherId", "PurchaseReturns", type: "int", nullable: true);
        migrationBuilder.AddColumn<Guid>("RequestId", "PurchaseReturns", type: "uniqueidentifier", nullable: true);
        migrationBuilder.CreateIndex("IX_PurchaseReturns_VoucherId_PurchaseInvoiceLineId", "PurchaseReturns",
            new[] { "VoucherId", "PurchaseInvoiceLineId" }, unique: true, filter: "[VoucherId] IS NOT NULL");
        migrationBuilder.CreateIndex("IX_PurchaseReturns_RequestId", "PurchaseReturns", "RequestId", unique: true, filter: "[RequestId] IS NOT NULL");
        migrationBuilder.AddForeignKey("FK_PurchaseReturns_PurchaseReturns_VoucherId", "PurchaseReturns",
            "VoucherId", "PurchaseReturns", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddCheckConstraint("CK_PurchaseReturns_Voucher", "PurchaseReturns",
            "[VoucherId] IS NULL OR ([VoucherId] <> [Id] AND [RequestId] IS NULL)");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM PurchaseReturns WHERE VoucherId IS NOT NULL OR RequestId IS NOT NULL) THROW 51018, 'Preserve return voucher grouping before rollback.', 1;");
        migrationBuilder.DropCheckConstraint("CK_PurchaseReturns_Voucher", "PurchaseReturns");
        migrationBuilder.DropForeignKey("FK_PurchaseReturns_PurchaseReturns_VoucherId", "PurchaseReturns");
        migrationBuilder.DropIndex("IX_PurchaseReturns_VoucherId_PurchaseInvoiceLineId", "PurchaseReturns");
        migrationBuilder.DropIndex("IX_PurchaseReturns_RequestId", "PurchaseReturns");
        migrationBuilder.DropColumn("VoucherId", "PurchaseReturns");
        migrationBuilder.DropColumn("RequestId", "PurchaseReturns");
    }
}
