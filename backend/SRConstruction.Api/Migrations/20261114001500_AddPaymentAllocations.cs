using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114001500_AddPaymentAllocations")]
public partial class AddPaymentAllocations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CustomerReceipts",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RaBillIssueId = table.Column<int>(type: "int", nullable: false),
                MoneyAccountId = table.Column<int>(type: "int", nullable: false),
                Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                ReceiptDate = table.Column<DateOnly>(type: "date", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Notes = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerReceipts", x => x.Id);
                table.CheckConstraint("CK_CustomerReceipts_Amount", "[Amount] > 0");
                table.ForeignKey("FK_CustomerReceipts_RaBillIssues_RaBillIssueId",
                    x => x.RaBillIssueId, "RaBillIssues", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_CustomerReceipts_MoneyAccounts_MoneyAccountId",
                    x => x.MoneyAccountId, "MoneyAccounts", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_CustomerReceipts_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SupplierPaymentAllocations",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PurchasePaymentId = table.Column<int>(type: "int", nullable: false),
                MoneyAccountId = table.Column<int>(type: "int", nullable: false),
                AllocatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                AllocatedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupplierPaymentAllocations", x => x.Id);
                table.ForeignKey("FK_SupplierPaymentAllocations_PurchasePayments_PurchasePaymentId",
                    x => x.PurchasePaymentId, "PurchasePayments", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_SupplierPaymentAllocations_MoneyAccounts_MoneyAccountId",
                    x => x.MoneyAccountId, "MoneyAccounts", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_SupplierPaymentAllocations_AspNetUsers_AllocatedByUserId",
                    x => x.AllocatedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_CustomerReceipts_RaBillIssueId",
            "CustomerReceipts", "RaBillIssueId");
        migrationBuilder.CreateIndex("IX_CustomerReceipts_MoneyAccountId",
            "CustomerReceipts", "MoneyAccountId");
        migrationBuilder.CreateIndex("IX_CustomerReceipts_PostedByUserId",
            "CustomerReceipts", "PostedByUserId");
        migrationBuilder.CreateIndex("IX_CustomerReceipts_Reference",
            "CustomerReceipts", "Reference", unique: true);
        migrationBuilder.CreateIndex("IX_SupplierPaymentAllocations_PurchasePaymentId",
            "SupplierPaymentAllocations", "PurchasePaymentId", unique: true);
        migrationBuilder.CreateIndex("IX_SupplierPaymentAllocations_MoneyAccountId",
            "SupplierPaymentAllocations", "MoneyAccountId");
        migrationBuilder.CreateIndex("IX_SupplierPaymentAllocations_AllocatedByUserId",
            "SupplierPaymentAllocations", "AllocatedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("CustomerReceipts");
        migrationBuilder.DropTable("SupplierPaymentAllocations");
    }
}
