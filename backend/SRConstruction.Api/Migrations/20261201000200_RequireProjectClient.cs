using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261201000200_RequireProjectClient")]
public sealed class RequireProjectClient : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Never silently delete or guess a client if a database contains legacy rows.
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM Projects WHERE CustomerId IS NULL) THROW 51024, 'Resolve unlinked projects before applying the mandatory client migration.', 1;");
        migrationBuilder.DropForeignKey("FK_Projects_Customers_CustomerId", "Projects");
        migrationBuilder.DropIndex("IX_Projects_CustomerId", "Projects");
        migrationBuilder.AlterColumn<int>("CustomerId", "Projects", type: "int", nullable: false,
            oldClrType: typeof(int), oldType: "int", oldNullable: true);
        migrationBuilder.DropColumn("ClientName", "Projects");
        migrationBuilder.CreateIndex("IX_Projects_CustomerId", "Projects", "CustomerId");
        migrationBuilder.AddForeignKey("FK_Projects_Customers_CustomerId", "Projects", "CustomerId",
            "Customers", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_Projects_Customers_CustomerId", "Projects");
        migrationBuilder.DropIndex("IX_Projects_CustomerId", "Projects");
        migrationBuilder.AlterColumn<int>("CustomerId", "Projects", type: "int", nullable: true,
            oldClrType: typeof(int), oldType: "int");
        migrationBuilder.AddColumn<string>("ClientName", "Projects", type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: "");
        migrationBuilder.Sql("UPDATE p SET ClientName = c.Name FROM Projects p JOIN Customers c ON c.Id = p.CustomerId;");
        migrationBuilder.CreateIndex("IX_Projects_CustomerId", "Projects", "CustomerId");
        migrationBuilder.AddForeignKey("FK_Projects_Customers_CustomerId", "Projects", "CustomerId",
            "Customers", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }
}
