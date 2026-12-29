using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261229112500_LinkCustomerCashProject")]
public sealed class LinkCustomerCashProject : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("ProjectId", "CustomerCashEntries", nullable: true);
        migrationBuilder.CreateIndex("IX_CustomerCashEntries_ProjectId", "CustomerCashEntries", "ProjectId");
        migrationBuilder.AddForeignKey("FK_CustomerCashEntries_Projects_ProjectId", "CustomerCashEntries", "ProjectId",
            "Projects", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM CustomerCashEntries WHERE ProjectId IS NOT NULL) THROW 51022, 'Preserve project-linked cash entries before rollback.', 1;");
        migrationBuilder.DropForeignKey("FK_CustomerCashEntries_Projects_ProjectId", "CustomerCashEntries");
        migrationBuilder.DropIndex("IX_CustomerCashEntries_ProjectId", "CustomerCashEntries");
        migrationBuilder.DropColumn("ProjectId", "CustomerCashEntries");
    }
}
