using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114001300_AddSalesCreditNotes")]
public partial class AddSalesCreditNotes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SalesCreditNotes",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RaBillIssueId = table.Column<int>(type: "int", nullable: false),
                CreditNumber = table.Column<string>(type: "nvarchar(50)",
                    maxLength: 50, nullable: false),
                CreditDate = table.Column<DateOnly>(type: "date", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)",
                    precision: 18, scale: 2, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(200)",
                    maxLength: 200, nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SalesCreditNotes", x => x.Id);
                table.CheckConstraint("CK_SalesCreditNotes_Amount", "[Amount] > 0");
                table.ForeignKey("FK_SalesCreditNotes_RaBillIssues_RaBillIssueId",
                    x => x.RaBillIssueId, "RaBillIssues", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_SalesCreditNotes_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_SalesCreditNotes_CreditNumber",
            "SalesCreditNotes", "CreditNumber", unique: true);
        migrationBuilder.CreateIndex("IX_SalesCreditNotes_RaBillIssueId",
            "SalesCreditNotes", "RaBillIssueId");
        migrationBuilder.CreateIndex("IX_SalesCreditNotes_PostedByUserId",
            "SalesCreditNotes", "PostedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("SalesCreditNotes");
    }
}
