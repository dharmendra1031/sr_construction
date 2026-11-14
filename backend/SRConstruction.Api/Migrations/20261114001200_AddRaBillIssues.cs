using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114001200_AddRaBillIssues")]
public partial class AddRaBillIssues : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RaBillIssues",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RaBillId = table.Column<int>(type: "int", nullable: false),
                CustomerId = table.Column<int>(type: "int", nullable: false),
                CustomerName = table.Column<string>(type: "nvarchar(150)",
                    maxLength: 150, nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)",
                    precision: 18, scale: 2, nullable: false),
                IssuedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                IssuedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RaBillIssues", x => x.Id);
                table.CheckConstraint("CK_RaBillIssues_Amount", "[Amount] > 0");
                table.ForeignKey("FK_RaBillIssues_RaBills_RaBillId", x => x.RaBillId,
                    "RaBills", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_RaBillIssues_Customers_CustomerId", x => x.CustomerId,
                    "Customers", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_RaBillIssues_AspNetUsers_IssuedByUserId",
                    x => x.IssuedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RaBillIssues_RaBillId", table: "RaBillIssues",
            column: "RaBillId", unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_RaBillIssues_CustomerId", table: "RaBillIssues",
            column: "CustomerId");
        migrationBuilder.CreateIndex(
            name: "IX_RaBillIssues_IssuedByUserId", table: "RaBillIssues",
            column: "IssuedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("RaBillIssues");
    }
}
