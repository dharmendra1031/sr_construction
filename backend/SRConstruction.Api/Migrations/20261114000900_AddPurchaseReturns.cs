using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114000900_AddPurchaseReturns")]
public partial class AddPurchaseReturns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PurchaseReturns",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PurchaseInvoiceLineId = table.Column<int>(type: "int", nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,3)",
                    precision: 18, scale: 3, nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)",
                    precision: 18, scale: 2, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(200)",
                    maxLength: 200, nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PurchaseReturns", x => x.Id);
                table.CheckConstraint("CK_PurchaseReturns_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0");
                table.CheckConstraint("CK_PurchaseReturns_Amount",
                    "CAST([Amount] AS decimal(18,2)) >= 0");
                table.ForeignKey("FK_PurchaseReturns_PurchaseInvoiceLines_PurchaseInvoiceLineId",
                    x => x.PurchaseInvoiceLineId, "PurchaseInvoiceLines", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_PurchaseReturns_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(
            name: "IX_PurchaseReturns_PurchaseInvoiceLineId_Id", table: "PurchaseReturns",
            columns: new[] { "PurchaseInvoiceLineId", "Id" });
        migrationBuilder.CreateIndex(
            name: "IX_PurchaseReturns_PostedByUserId", table: "PurchaseReturns",
            column: "PostedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("PurchaseReturns");
    }
}
