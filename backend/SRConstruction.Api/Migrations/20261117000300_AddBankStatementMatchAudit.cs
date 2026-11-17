using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261117000300_AddBankStatementMatchAudit")]
public partial class AddBankStatementMatchAudit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BankStatementMatchAudits",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BankStatementEntryId = table.Column<int>(type: "int", nullable: false),
                Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                SourceKind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                SourceId = table.Column<int>(type: "int", nullable: false),
                Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                PerformedByUserId = table.Column<int>(type: "int", nullable: false),
                PerformedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BankStatementMatchAudits", x => x.Id);
                table.ForeignKey("FK_BankStatementMatchAudits_BankStatementEntries_BankStatementEntryId",
                    x => x.BankStatementEntryId, "BankStatementEntries", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_BankStatementMatchAudits_AspNetUsers_PerformedByUserId",
                    x => x.PerformedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_BankStatementMatchAudits_BankStatementEntryId",
            "BankStatementMatchAudits", "BankStatementEntryId");
        migrationBuilder.CreateIndex("IX_BankStatementMatchAudits_PerformedByUserId",
            "BankStatementMatchAudits", "PerformedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("BankStatementMatchAudits");
    }
}
