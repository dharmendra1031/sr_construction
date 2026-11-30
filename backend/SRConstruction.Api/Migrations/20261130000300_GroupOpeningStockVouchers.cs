using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261130000300_GroupOpeningStockVouchers")]
public sealed class GroupOpeningStockVouchers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("VoucherId", "OpeningStockEntries", type: "int", nullable: true);
        migrationBuilder.AddColumn<Guid>("RequestId", "OpeningStockEntries", type: "uniqueidentifier", nullable: true);
        migrationBuilder.CreateIndex("IX_OpeningStockEntries_VoucherId", "OpeningStockEntries", "VoucherId");
        migrationBuilder.CreateIndex("IX_OpeningStockEntries_RequestId", "OpeningStockEntries", "RequestId", unique: true, filter: "[RequestId] IS NOT NULL");
        migrationBuilder.AddForeignKey("FK_OpeningStockEntries_OpeningStockEntries_VoucherId", "OpeningStockEntries",
            "VoucherId", "OpeningStockEntries", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddCheckConstraint("CK_OpeningStock_Voucher", "OpeningStockEntries",
            "[VoucherId] IS NULL OR ([VoucherId] <> [Id] AND [RequestId] IS NULL)");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM OpeningStockEntries WHERE VoucherId IS NOT NULL OR RequestId IS NOT NULL) THROW 51019, 'Preserve opening stock voucher grouping before rollback.', 1;");
        migrationBuilder.DropCheckConstraint("CK_OpeningStock_Voucher", "OpeningStockEntries");
        migrationBuilder.DropForeignKey("FK_OpeningStockEntries_OpeningStockEntries_VoucherId", "OpeningStockEntries");
        migrationBuilder.DropIndex("IX_OpeningStockEntries_VoucherId", "OpeningStockEntries");
        migrationBuilder.DropIndex("IX_OpeningStockEntries_RequestId", "OpeningStockEntries");
        migrationBuilder.DropColumn("VoucherId", "OpeningStockEntries");
        migrationBuilder.DropColumn("RequestId", "OpeningStockEntries");
    }
}
