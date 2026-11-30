using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261130000500_GroupCustomerReceiptVouchers")]
public sealed class GroupCustomerReceiptVouchers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("VoucherId", "CustomerReceipts", type: "int", nullable: true);
        migrationBuilder.DropIndex("IX_CustomerReceipts_Reference", "CustomerReceipts");
        migrationBuilder.CreateIndex("IX_CustomerReceipts_Reference", "CustomerReceipts", "Reference",
            unique: true, filter: "[VoucherId] IS NULL");
        migrationBuilder.CreateIndex("IX_CustomerReceipts_VoucherId_RaBillIssueId", "CustomerReceipts",
            new[] { "VoucherId", "RaBillIssueId" }, unique: true, filter: "[VoucherId] IS NOT NULL");
        migrationBuilder.AddForeignKey("FK_CustomerReceipts_CustomerReceipts_VoucherId", "CustomerReceipts",
            "VoucherId", "CustomerReceipts", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddCheckConstraint("CK_CustomerReceipts_Voucher", "CustomerReceipts", "[VoucherId] IS NULL OR [VoucherId] <> [Id]");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM CustomerReceipts WHERE VoucherId IS NOT NULL) THROW 51021, 'Preserve receipt voucher allocations before rollback.', 1;");
        migrationBuilder.DropCheckConstraint("CK_CustomerReceipts_Voucher", "CustomerReceipts");
        migrationBuilder.DropForeignKey("FK_CustomerReceipts_CustomerReceipts_VoucherId", "CustomerReceipts");
        migrationBuilder.DropIndex("IX_CustomerReceipts_VoucherId_RaBillIssueId", "CustomerReceipts");
        migrationBuilder.DropIndex("IX_CustomerReceipts_Reference", "CustomerReceipts");
        migrationBuilder.DropColumn("VoucherId", "CustomerReceipts");
        migrationBuilder.CreateIndex("IX_CustomerReceipts_Reference", "CustomerReceipts", "Reference", unique: true);
    }
}
