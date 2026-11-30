using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261130000100_GroupSiteMaterialIssues")]
public sealed class GroupSiteMaterialIssues : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("IssueVoucherId", "StockMovements", type: "int", nullable: true);
        migrationBuilder.AddColumn<Guid>("IssueRequestId", "StockMovements", type: "uniqueidentifier", nullable: true);
        migrationBuilder.CreateIndex("IX_StockMovements_IssueVoucherId_MaterialId", "StockMovements",
            new[] { "IssueVoucherId", "MaterialId" }, unique: true, filter: "[IssueVoucherId] IS NOT NULL");
        migrationBuilder.CreateIndex("IX_StockMovements_IssueRequestId", "StockMovements", "IssueRequestId", unique: true, filter: "[IssueRequestId] IS NOT NULL");
        migrationBuilder.AddForeignKey("FK_StockMovements_StockMovements_IssueVoucherId", "StockMovements",
            "IssueVoucherId", "StockMovements", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddCheckConstraint("CK_StockMovements_IssueVoucher", "StockMovements",
            "([IssueVoucherId] IS NULL OR ([Kind] = 2 AND [IssueVoucherId] <> [Id] AND [IssueRequestId] IS NULL)) AND ([IssueRequestId] IS NULL OR [Kind] = 2)");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM StockMovements WHERE IssueVoucherId IS NOT NULL OR IssueRequestId IS NOT NULL) THROW 51017, 'Preserve issue voucher grouping before rollback.', 1;");
        migrationBuilder.DropCheckConstraint("CK_StockMovements_IssueVoucher", "StockMovements");
        migrationBuilder.DropForeignKey("FK_StockMovements_StockMovements_IssueVoucherId", "StockMovements");
        migrationBuilder.DropIndex("IX_StockMovements_IssueVoucherId_MaterialId", "StockMovements");
        migrationBuilder.DropIndex("IX_StockMovements_IssueRequestId", "StockMovements");
        migrationBuilder.DropColumn("IssueVoucherId", "StockMovements");
        migrationBuilder.DropColumn("IssueRequestId", "StockMovements");
    }
}
