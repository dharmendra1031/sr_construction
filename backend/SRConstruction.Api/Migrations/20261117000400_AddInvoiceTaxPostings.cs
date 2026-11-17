using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261117000400_AddInvoiceTaxPostings")]
public partial class AddInvoiceTaxPostings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "InvoiceTaxPostings",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DocumentType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                DocumentId = table.Column<int>(type: "int", nullable: false),
                InvoiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                InvoiceNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                SellerGstin = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                BuyerGstin = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                SellerStateCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                PlaceOfSupplyStateCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                TaxMode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                TdsSection = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                TdsRate = table.Column<decimal>(type: "decimal(7,3)", nullable: false),
                TaxableAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Cgst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Sgst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Igst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                GstTotal = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                InvoiceTotal = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                EstimatedTds = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvoiceTaxPostings", x => x.Id);
                table.ForeignKey("FK_InvoiceTaxPostings_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_InvoiceTaxPostings_DocumentType_DocumentId",
            "InvoiceTaxPostings", new[] { "DocumentType", "DocumentId" }, unique: true);
        migrationBuilder.CreateIndex("IX_InvoiceTaxPostings_InvoiceDate",
            "InvoiceTaxPostings", "InvoiceDate");
        migrationBuilder.CreateIndex("IX_InvoiceTaxPostings_PostedByUserId",
            "InvoiceTaxPostings", "PostedByUserId");

        migrationBuilder.CreateTable(
            name: "InvoiceTaxLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                InvoiceTaxPostingId = table.Column<int>(type: "int", nullable: false),
                SourceLineId = table.Column<int>(type: "int", nullable: false),
                HsnSac = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                TaxableAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                GstRate = table.Column<decimal>(type: "decimal(7,3)", nullable: false),
                Cgst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Sgst = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Igst = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvoiceTaxLines", x => x.Id);
                table.ForeignKey("FK_InvoiceTaxLines_InvoiceTaxPostings_InvoiceTaxPostingId",
                    x => x.InvoiceTaxPostingId, "InvoiceTaxPostings", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            "IX_InvoiceTaxLines_InvoiceTaxPostingId_SourceLineId",
            "InvoiceTaxLines", new[] { "InvoiceTaxPostingId", "SourceLineId" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("InvoiceTaxLines");
        migrationBuilder.DropTable("InvoiceTaxPostings");
    }
}
