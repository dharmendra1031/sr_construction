using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261201000100_LinkProjectCustomer")]
public sealed class LinkProjectCustomer : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("CustomerId", "Projects", type: "int", nullable: true);
        migrationBuilder.CreateIndex("IX_Projects_CustomerId", "Projects", "CustomerId");
        migrationBuilder.AddForeignKey("FK_Projects_Customers_CustomerId", "Projects", "CustomerId",
            "Customers", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        // Do not infer identity from names or rewrite posted financial records.
        // Existing projects remain unlinked until explicitly reviewed.
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM Projects WHERE CustomerId IS NOT NULL) THROW 51023, 'Preserve verified project client links before rollback.', 1;");
        migrationBuilder.DropForeignKey("FK_Projects_Customers_CustomerId", "Projects");
        migrationBuilder.DropIndex("IX_Projects_CustomerId", "Projects");
        migrationBuilder.DropColumn("CustomerId", "Projects");
    }
}
