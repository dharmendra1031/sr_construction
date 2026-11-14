using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114000500_AddStockMovements")]
public partial class AddStockMovements : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StockMovements",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SiteId = table.Column<int>(type: "int", nullable: false),
                MaterialId = table.Column<int>(type: "int", nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
                BookQuantity = table.Column<decimal>(type: "decimal(18,3)",
                    precision: 18, scale: 3, nullable: false),
                QuantityChange = table.Column<decimal>(type: "decimal(18,3)",
                    precision: 18, scale: 3, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(200)",
                    maxLength: 200, nullable: false),
                WorkFront = table.Column<string>(type: "nvarchar(150)",
                    maxLength: 150, nullable: false),
                IssuedTo = table.Column<string>(type: "nvarchar(120)",
                    maxLength: 120, nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockMovements", x => x.Id);
                table.CheckConstraint("CK_StockMovements_Kind", "[Kind] IN (1,2)");
                table.CheckConstraint("CK_StockMovements_Change",
                    "CAST([QuantityChange] AS decimal(18,3)) <> 0 AND " +
                    "([Kind] = 1 OR CAST([QuantityChange] AS decimal(18,3)) < 0)");
                table.ForeignKey("FK_StockMovements_Sites_SiteId",
                    x => x.SiteId, "Sites", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_StockMovements_Materials_MaterialId",
                    x => x.MaterialId, "Materials", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_StockMovements_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_SiteId_MaterialId_Id",
            table: "StockMovements",
            columns: new[] { "SiteId", "MaterialId", "Id" });
        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_Kind_Id", table: "StockMovements",
            columns: new[] { "Kind", "Id" });
        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_MaterialId", table: "StockMovements",
            column: "MaterialId");
        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_PostedByUserId", table: "StockMovements",
            column: "PostedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("StockMovements");
    }
}
