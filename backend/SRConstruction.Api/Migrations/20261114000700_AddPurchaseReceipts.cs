using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114000700_AddPurchaseReceipts")]
public partial class AddPurchaseReceipts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PurchaseReceipts",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PurchaseInvoiceId = table.Column<int>(type: "int", nullable: false),
                ReceivedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ReceivedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PurchaseReceipts", x => x.Id);
                table.ForeignKey("FK_PurchaseReceipts_PurchaseInvoices_PurchaseInvoiceId",
                    x => x.PurchaseInvoiceId, "PurchaseInvoices", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_PurchaseReceipts_AspNetUsers_ReceivedByUserId",
                    x => x.ReceivedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PurchaseReceipts_PurchaseInvoiceId",
            table: "PurchaseReceipts", column: "PurchaseInvoiceId", unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_PurchaseReceipts_ReceivedByUserId",
            table: "PurchaseReceipts", column: "ReceivedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("PurchaseReceipts");
    }
}
