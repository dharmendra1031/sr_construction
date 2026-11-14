using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114000800_AddPurchasePayments")]
public partial class AddPurchasePayments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PurchasePayments",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PurchaseInvoiceId = table.Column<int>(type: "int", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)",
                    precision: 18, scale: 2, nullable: false),
                PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                Method = table.Column<string>(type: "nvarchar(20)",
                    maxLength: 20, nullable: false),
                Reference = table.Column<string>(type: "nvarchar(100)",
                    maxLength: 100, nullable: false),
                Notes = table.Column<string>(type: "nvarchar(300)",
                    maxLength: 300, nullable: false),
                RecordedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RecordedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PurchasePayments", x => x.Id);
                table.CheckConstraint("CK_PurchasePayments_Amount",
                    "CAST([Amount] AS decimal(18,2)) > 0");
                table.ForeignKey("FK_PurchasePayments_PurchaseInvoices_PurchaseInvoiceId",
                    x => x.PurchaseInvoiceId, "PurchaseInvoices", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_PurchasePayments_AspNetUsers_RecordedByUserId",
                    x => x.RecordedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PurchasePayments_PurchaseInvoiceId_Reference",
            table: "PurchasePayments", columns: new[] { "PurchaseInvoiceId", "Reference" },
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_PurchasePayments_RecordedByUserId",
            table: "PurchasePayments", column: "RecordedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("PurchasePayments");
    }
}
