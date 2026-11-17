using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261117000100_AddSupplierPaymentReversals")]
public partial class AddSupplierPaymentReversals : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SupplierPaymentReversals",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PurchasePaymentId = table.Column<int>(type: "int", nullable: false),
                ReversalDate = table.Column<DateOnly>(type: "date", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(200)",
                    maxLength: 200, nullable: false),
                FundsRestoredConfirmed = table.Column<bool>(type: "bit", nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupplierPaymentReversals", x => x.Id);
                table.ForeignKey(
                    "FK_SupplierPaymentReversals_PurchasePayments_PurchasePaymentId",
                    x => x.PurchasePaymentId, "PurchasePayments", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    "FK_SupplierPaymentReversals_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            "IX_SupplierPaymentReversals_PurchasePaymentId",
            "SupplierPaymentReversals", "PurchasePaymentId", unique: true);
        migrationBuilder.CreateIndex(
            "IX_SupplierPaymentReversals_PostedByUserId",
            "SupplierPaymentReversals", "PostedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("SupplierPaymentReversals");
    }
}
