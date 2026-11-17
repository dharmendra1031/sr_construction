using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261117000200_AddBankReconciliation")]
public partial class AddBankReconciliation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "BankStatementEntries",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BankAccountId = table.Column<int>(type: "int", nullable: false),
                TransactionDate = table.Column<DateOnly>(type: "date", nullable: false),
                Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                Direction = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                MatchedSourceKind = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                MatchedSourceId = table.Column<int>(type: "int", nullable: true),
                MatchedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                MatchedByUserId = table.Column<int>(type: "int", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BankStatementEntries", x => x.Id);
                table.ForeignKey("FK_BankStatementEntries_MoneyAccounts_BankAccountId",
                    x => x.BankAccountId, "MoneyAccounts", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_BankStatementEntries_AspNetUsers_CreatedByUserId",
                    x => x.CreatedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_BankStatementEntries_AspNetUsers_MatchedByUserId",
                    x => x.MatchedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.AddCheckConstraint("CK_BankStatementEntries_Amount",
            "BankStatementEntries", "[Amount] > 0");
        migrationBuilder.CreateIndex("IX_BankStatementEntries_BankAccountId_Reference",
            "BankStatementEntries", new[] { "BankAccountId", "Reference" }, unique: true);
        migrationBuilder.CreateIndex(
            "IX_BankStatementEntries_BankAccountId_MatchedSourceKind_MatchedSourceId",
            "BankStatementEntries",
            new[] { "BankAccountId", "MatchedSourceKind", "MatchedSourceId" },
            unique: true,
            filter: "[MatchedSourceKind] IS NOT NULL AND [MatchedSourceId] IS NOT NULL");
        migrationBuilder.CreateIndex("IX_BankStatementEntries_CreatedByUserId",
            "BankStatementEntries", "CreatedByUserId");
        migrationBuilder.CreateIndex("IX_BankStatementEntries_MatchedByUserId",
            "BankStatementEntries", "MatchedByUserId");

        migrationBuilder.CreateTable(
            name: "BankStatementClosings",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BankAccountId = table.Column<int>(type: "int", nullable: false),
                ClosingDate = table.Column<DateOnly>(type: "date", nullable: false),
                ClosingBalance = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                RecordedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                RecordedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BankStatementClosings", x => x.Id);
                table.ForeignKey("FK_BankStatementClosings_MoneyAccounts_BankAccountId",
                    x => x.BankAccountId, "MoneyAccounts", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_BankStatementClosings_AspNetUsers_RecordedByUserId",
                    x => x.RecordedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.AddCheckConstraint("CK_BankStatementClosings_Balance",
            "BankStatementClosings", "[ClosingBalance] >= 0");
        migrationBuilder.CreateIndex("IX_BankStatementClosings_BankAccountId_ClosingDate",
            "BankStatementClosings", new[] { "BankAccountId", "ClosingDate" }, unique: true);
        migrationBuilder.CreateIndex("IX_BankStatementClosings_RecordedByUserId",
            "BankStatementClosings", "RecordedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("BankStatementEntries");
        migrationBuilder.DropTable("BankStatementClosings");
    }
}
