using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114001000_AddRaBillDrafts")]
public partial class AddRaBillDrafts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RaBills",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ProjectId = table.Column<int>(type: "int", nullable: false),
                BillNumber = table.Column<string>(type: "nvarchar(50)",
                    maxLength: 50, nullable: false),
                BillDate = table.Column<DateOnly>(type: "date", nullable: false),
                PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                Notes = table.Column<string>(type: "nvarchar(500)",
                    maxLength: 500, nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RaBills", x => x.Id);
                table.ForeignKey("FK_RaBills_Projects_ProjectId",
                    x => x.ProjectId, "Projects", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_RaBills_AspNetUsers_CreatedByUserId",
                    x => x.CreatedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RaBillLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RaBillId = table.Column<int>(type: "int", nullable: false),
                Description = table.Column<string>(type: "nvarchar(200)",
                    maxLength: 200, nullable: false),
                Unit = table.Column<string>(type: "nvarchar(30)",
                    maxLength: 30, nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,3)",
                    precision: 18, scale: 3, nullable: false),
                Rate = table.Column<decimal>(type: "decimal(18,2)",
                    precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RaBillLines", x => x.Id);
                table.CheckConstraint("CK_RaBillLines_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0");
                table.CheckConstraint("CK_RaBillLines_Rate",
                    "CAST([Rate] AS decimal(18,2)) >= 0");
                table.ForeignKey("FK_RaBillLines_RaBills_RaBillId",
                    x => x.RaBillId, "RaBills", "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex("IX_RaBills_ProjectId_BillNumber",
            "RaBills", new[] { "ProjectId", "BillNumber" }, unique: true);
        migrationBuilder.CreateIndex("IX_RaBills_CreatedByUserId",
            "RaBills", "CreatedByUserId");
        migrationBuilder.CreateIndex("IX_RaBillLines_RaBillId",
            "RaBillLines", "RaBillId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("RaBillLines");
        migrationBuilder.DropTable("RaBills");
    }
}
