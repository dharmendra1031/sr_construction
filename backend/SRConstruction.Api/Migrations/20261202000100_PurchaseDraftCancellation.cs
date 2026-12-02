using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261202000100_PurchaseDraftCancellation")]
public sealed class PurchaseDraftCancellation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>("CancelledUtc", "PurchaseInvoices", type: "datetime2", nullable: true);
        migrationBuilder.AddColumn<int>("CancelledByUserId", "PurchaseInvoices", type: "int", nullable: true);
        migrationBuilder.AddColumn<string>("CancellationReason", "PurchaseInvoices", type: "nvarchar(200)", maxLength: 200, nullable: true);
        migrationBuilder.AddCheckConstraint("CK_PurchaseInvoices_Cancellation", "PurchaseInvoices", "[CancelledUtc] IS NULL AND [CancelledByUserId] IS NULL AND [CancellationReason] IS NULL OR [CancelledUtc] IS NOT NULL AND [CancelledByUserId] IS NOT NULL AND [CancellationReason] IS NOT NULL");
        migrationBuilder.CreateIndex("IX_PurchaseInvoices_CancelledByUserId", "PurchaseInvoices", "CancelledByUserId");
        migrationBuilder.AddForeignKey("FK_PurchaseInvoices_AspNetUsers_CancelledByUserId", "PurchaseInvoices", "CancelledByUserId", "AspNetUsers", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.DropIndex("IX_PurchaseInvoices_SupplierId_InvoiceNumber", "PurchaseInvoices");
        migrationBuilder.CreateIndex("IX_PurchaseInvoices_SupplierId_InvoiceNumber", "PurchaseInvoices", new[] { "SupplierId", "InvoiceNumber" }, unique: true, filter: "[CancelledUtc] IS NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM PurchaseInvoices WHERE CancelledUtc IS NOT NULL) THROW 51026, 'Purchase cancellation history cannot be discarded by migration rollback.', 1;");
        migrationBuilder.DropIndex("IX_PurchaseInvoices_SupplierId_InvoiceNumber", "PurchaseInvoices");
        migrationBuilder.CreateIndex("IX_PurchaseInvoices_SupplierId_InvoiceNumber", "PurchaseInvoices", new[] { "SupplierId", "InvoiceNumber" }, unique: true);
        migrationBuilder.DropForeignKey("FK_PurchaseInvoices_AspNetUsers_CancelledByUserId", "PurchaseInvoices");
        migrationBuilder.DropIndex("IX_PurchaseInvoices_CancelledByUserId", "PurchaseInvoices");
        migrationBuilder.DropCheckConstraint("CK_PurchaseInvoices_Cancellation", "PurchaseInvoices");
        migrationBuilder.DropColumn("CancellationReason", "PurchaseInvoices");
        migrationBuilder.DropColumn("CancelledByUserId", "PurchaseInvoices");
        migrationBuilder.DropColumn("CancelledUtc", "PurchaseInvoices");
    }
}
