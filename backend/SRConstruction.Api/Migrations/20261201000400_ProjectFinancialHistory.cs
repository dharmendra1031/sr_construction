using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261201000400_ProjectFinancialHistory")]
public sealed class ProjectFinancialHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ProjectFinancialEvents",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                ProjectId = table.Column<int>(type: "int", nullable: false),
                Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                PerformedByUserId = table.Column<int>(type: "int", nullable: false),
                PerformedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProjectFinancialEvents", x => x.Id);
                table.ForeignKey("FK_ProjectFinancialEvents_Projects_ProjectId", x => x.ProjectId, "Projects", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ProjectFinancialEvents_AspNetUsers_PerformedByUserId", x => x.PerformedByUserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_ProjectFinancialEvents_ProjectId", "ProjectFinancialEvents", "ProjectId");
        migrationBuilder.CreateIndex("IX_ProjectFinancialEvents_PerformedByUserId", "ProjectFinancialEvents", "PerformedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM ProjectFinancialEvents) THROW 51025, 'Project financial audit history cannot be discarded by migration rollback.', 1;");
        migrationBuilder.DropTable("ProjectFinancialEvents");
    }
}
