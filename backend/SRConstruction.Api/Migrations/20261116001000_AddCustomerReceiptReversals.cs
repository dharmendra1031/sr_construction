using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261116001000_AddCustomerReceiptReversals")]
public partial class AddCustomerReceiptReversals : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CustomerReceiptReversals",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CustomerReceiptId = table.Column<int>(type: "int", nullable: false),
                ReversalDate = table.Column<DateOnly>(type: "date", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(200)",
                    maxLength: 200, nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerReceiptReversals", x => x.Id);
                table.ForeignKey(
                    "FK_CustomerReceiptReversals_CustomerReceipts_CustomerReceiptId",
                    x => x.CustomerReceiptId, "CustomerReceipts", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    "FK_CustomerReceiptReversals_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            "IX_CustomerReceiptReversals_CustomerReceiptId",
            "CustomerReceiptReversals", "CustomerReceiptId", unique: true);
        migrationBuilder.CreateIndex(
            "IX_CustomerReceiptReversals_PostedByUserId",
            "CustomerReceiptReversals", "PostedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("CustomerReceiptReversals");
    }
}
