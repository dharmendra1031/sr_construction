using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261129000500_SnapshotMaterialIssueCost")]
public sealed class SnapshotMaterialIssueCost : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>("IssueCost", "StockMovements", type: "decimal(18,2)",
            precision: 18, scale: 2, nullable: true);
        migrationBuilder.AddCheckConstraint("CK_StockMovements_IssueCost", "StockMovements", "[IssueCost] IS NULL OR ([Kind] = 2 AND CAST([IssueCost] AS decimal(18,2)) >= 0)");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM StockMovements WHERE IssueCost IS NOT NULL) THROW 51015, 'Preserve posted issue costs before rollback.', 1;");
        migrationBuilder.DropCheckConstraint("CK_StockMovements_IssueCost", "StockMovements");
        migrationBuilder.DropColumn("IssueCost", "StockMovements");
    }
}
