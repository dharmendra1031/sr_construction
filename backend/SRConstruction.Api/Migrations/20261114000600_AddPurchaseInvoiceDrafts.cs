using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114000600_AddPurchaseInvoiceDrafts")]
public partial class AddPurchaseInvoiceDrafts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PurchaseInvoices",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SupplierId = table.Column<int>(type: "int", nullable: false),
                SiteId = table.Column<int>(type: "int", nullable: false),
                InvoiceNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                InvoiceDate = table.Column<DateOnly>(type: "date", nullable: false),
                Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PurchaseInvoices", x => x.Id);
                table.ForeignKey("FK_PurchaseInvoices_Suppliers_SupplierId", x => x.SupplierId,
                    "Suppliers", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_PurchaseInvoices_Sites_SiteId", x => x.SiteId,
                    "Sites", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_PurchaseInvoices_AspNetUsers_CreatedByUserId", x => x.CreatedByUserId,
                    "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PurchaseInvoiceLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PurchaseInvoiceId = table.Column<int>(type: "int", nullable: false),
                MaterialId = table.Column<int>(type: "int", nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Unit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PurchaseInvoiceLines", x => x.Id);
                table.CheckConstraint("CK_PurchaseLines_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Quantity] AS decimal(18,3)) <= 1000000");
                table.CheckConstraint("CK_PurchaseLines_Price",
                    "CAST([UnitPrice] AS decimal(18,2)) >= 0 AND CAST([UnitPrice] AS decimal(18,2)) <= 1000000");
                table.ForeignKey("FK_PurchaseInvoiceLines_PurchaseInvoices_PurchaseInvoiceId",
                    x => x.PurchaseInvoiceId, "PurchaseInvoices", "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_PurchaseInvoiceLines_Materials_MaterialId", x => x.MaterialId,
                    "Materials", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_PurchaseInvoices_SupplierId_InvoiceNumber",
            "PurchaseInvoices", new[] { "SupplierId", "InvoiceNumber" }, unique: true);
        migrationBuilder.CreateIndex("IX_PurchaseInvoices_SiteId", "PurchaseInvoices", "SiteId");
        migrationBuilder.CreateIndex("IX_PurchaseInvoices_CreatedByUserId", "PurchaseInvoices", "CreatedByUserId");
        migrationBuilder.CreateIndex("IX_PurchaseInvoiceLines_PurchaseInvoiceId_MaterialId",
            "PurchaseInvoiceLines", new[] { "PurchaseInvoiceId", "MaterialId" }, unique: true);
        migrationBuilder.CreateIndex("IX_PurchaseInvoiceLines_MaterialId",
            "PurchaseInvoiceLines", "MaterialId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("PurchaseInvoiceLines");
        migrationBuilder.DropTable("PurchaseInvoices");
    }
}
