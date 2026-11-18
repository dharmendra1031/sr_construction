using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261118000100_AddTaxAdjustmentsAndSupplierTds")]
public partial class AddTaxAdjustmentsAndSupplierTds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "InvoiceTaxAdjustments",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                InvoiceTaxPostingId = table.Column<int>(type: "int", nullable: false),
                SourceType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                SourceId = table.Column<int>(type: "int", nullable: false),
                SourceNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                AdjustmentDate = table.Column<DateOnly>(type: "date", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                TaxableAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Cgst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Sgst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Igst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvoiceTaxAdjustments", x => x.Id);
                table.ForeignKey("FK_InvoiceTaxAdjustments_InvoiceTaxPostings_InvoiceTaxPostingId",
                    x => x.InvoiceTaxPostingId, "InvoiceTaxPostings", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_InvoiceTaxAdjustments_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_InvoiceTaxAdjustments_InvoiceTaxPostingId",
            "InvoiceTaxAdjustments", "InvoiceTaxPostingId");
        migrationBuilder.CreateIndex("IX_InvoiceTaxAdjustments_PostedByUserId",
            "InvoiceTaxAdjustments", "PostedByUserId");
        migrationBuilder.CreateIndex("IX_InvoiceTaxAdjustments_SourceType_SourceId",
            "InvoiceTaxAdjustments", new[] { "SourceType", "SourceId" }, unique: true);

        migrationBuilder.CreateTable(
            name: "InvoiceTaxAdjustmentLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                InvoiceTaxAdjustmentId = table.Column<int>(type: "int", nullable: false),
                SourceLineId = table.Column<int>(type: "int", nullable: false),
                TaxableAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Cgst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Sgst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Igst = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvoiceTaxAdjustmentLines", x => x.Id);
                table.ForeignKey("FK_InvoiceTaxAdjustmentLines_InvoiceTaxAdjustments_InvoiceTaxAdjustmentId",
                    x => x.InvoiceTaxAdjustmentId, "InvoiceTaxAdjustments", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            "IX_InvoiceTaxAdjustmentLines_InvoiceTaxAdjustmentId_SourceLineId",
            "InvoiceTaxAdjustmentLines",
            new[] { "InvoiceTaxAdjustmentId", "SourceLineId" }, unique: true);

        migrationBuilder.CreateTable(
            name: "SupplierTdsWithholdings",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PurchaseInvoiceId = table.Column<int>(type: "int", nullable: false),
                InvoiceTaxPostingId = table.Column<int>(type: "int", nullable: false),
                DeductionDate = table.Column<DateOnly>(type: "date", nullable: false),
                Section = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                TaxableBase = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Rate = table.Column<decimal>(type: "decimal(7,3)", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupplierTdsWithholdings", x => x.Id);
                table.ForeignKey("FK_SupplierTdsWithholdings_PurchaseInvoices_PurchaseInvoiceId",
                    x => x.PurchaseInvoiceId, "PurchaseInvoices", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_SupplierTdsWithholdings_InvoiceTaxPostings_InvoiceTaxPostingId",
                    x => x.InvoiceTaxPostingId, "InvoiceTaxPostings", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_SupplierTdsWithholdings_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_SupplierTdsWithholdings_PurchaseInvoiceId",
            "SupplierTdsWithholdings", "PurchaseInvoiceId", unique: true);
        migrationBuilder.CreateIndex("IX_SupplierTdsWithholdings_InvoiceTaxPostingId",
            "SupplierTdsWithholdings", "InvoiceTaxPostingId", unique: true);
        migrationBuilder.CreateIndex("IX_SupplierTdsWithholdings_Reference",
            "SupplierTdsWithholdings", "Reference", unique: true);
        migrationBuilder.CreateIndex("IX_SupplierTdsWithholdings_PostedByUserId",
            "SupplierTdsWithholdings", "PostedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("InvoiceTaxAdjustmentLines");
        migrationBuilder.DropTable("SupplierTdsWithholdings");
        migrationBuilder.DropTable("InvoiceTaxAdjustments");
    }
}
