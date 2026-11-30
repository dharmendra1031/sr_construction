using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261130000600_GroupSupplierPaymentVouchers")]
public sealed class GroupSupplierPaymentVouchers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("VoucherId", "PurchasePayments", type: "int", nullable: true);
        migrationBuilder.CreateIndex("IX_PurchasePayments_VoucherId_PurchaseInvoiceId", "PurchasePayments",
            new[] { "VoucherId", "PurchaseInvoiceId" }, unique: true, filter: "[VoucherId] IS NOT NULL");
        migrationBuilder.AddForeignKey("FK_PurchasePayments_PurchasePayments_VoucherId", "PurchasePayments",
            "VoucherId", "PurchasePayments", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddCheckConstraint("CK_PurchasePayments_Voucher", "PurchasePayments", "[VoucherId] IS NULL OR [VoucherId] <> [Id]");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM PurchasePayments WHERE VoucherId IS NOT NULL) THROW 51022, 'Preserve supplier payment allocations before rollback.', 1;");
        migrationBuilder.DropCheckConstraint("CK_PurchasePayments_Voucher", "PurchasePayments");
        migrationBuilder.DropForeignKey("FK_PurchasePayments_PurchasePayments_VoucherId", "PurchasePayments");
        migrationBuilder.DropIndex("IX_PurchasePayments_VoucherId_PurchaseInvoiceId", "PurchasePayments");
        migrationBuilder.DropColumn("VoucherId", "PurchasePayments");
    }
}
