using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261201000300_ProjectFinancialClosure")]
public sealed class ProjectFinancialClosure : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>("FinanciallyClosedUtc", "Projects", type: "datetime2", nullable: true);
        migrationBuilder.AddCheckConstraint("CK_Projects_FinanciallyClosed", "Projects",
            "[FinanciallyClosedUtc] IS NULL OR [IsActive] = 0");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM Projects WHERE FinanciallyClosedUtc IS NOT NULL) THROW 51025, 'Reopen financially closed projects before removing closure protection.', 1;");
        migrationBuilder.DropCheckConstraint("CK_Projects_FinanciallyClosed", "Projects");
        migrationBuilder.DropColumn("FinanciallyClosedUtc", "Projects");
    }
}
