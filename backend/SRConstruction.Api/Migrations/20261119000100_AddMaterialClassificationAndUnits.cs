using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261119000100_AddMaterialClassificationAndUnits")]
public partial class AddMaterialClassificationAndUnits : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MaterialClassifications",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Level = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                ParentId = table.Column<int>(type: "int", nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MaterialClassifications", x => x.Id);
                table.ForeignKey("FK_MaterialClassifications_MaterialClassifications_ParentId",
                    x => x.ParentId, "MaterialClassifications", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MaterialUnits",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                Symbol = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                UnitType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
            },
            constraints: table => table.PrimaryKey("PK_MaterialUnits", x => x.Id));

        migrationBuilder.AddColumn<int>(
            name: "ClassificationId", table: "Materials", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(
            name: "UnitId", table: "Materials", type: "int", nullable: true);

        migrationBuilder.CreateIndex("IX_MaterialClassifications_Code",
            "MaterialClassifications", "Code", unique: true);
        migrationBuilder.CreateIndex("IX_MaterialClassifications_ParentId",
            "MaterialClassifications", "ParentId");
        migrationBuilder.CreateIndex("IX_MaterialUnits_Code",
            "MaterialUnits", "Code", unique: true);
        migrationBuilder.CreateIndex("IX_Materials_ClassificationId",
            "Materials", "ClassificationId");
        migrationBuilder.CreateIndex("IX_Materials_UnitId", "Materials", "UnitId");
        migrationBuilder.AddForeignKey(
            name: "FK_Materials_MaterialClassifications_ClassificationId",
            table: "Materials", column: "ClassificationId",
            principalTable: "MaterialClassifications", principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddForeignKey(
            name: "FK_Materials_MaterialUnits_UnitId",
            table: "Materials", column: "UnitId",
            principalTable: "MaterialUnits", principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_Materials_MaterialClassifications_ClassificationId", "Materials");
        migrationBuilder.DropForeignKey("FK_Materials_MaterialUnits_UnitId", "Materials");
        migrationBuilder.DropIndex("IX_Materials_ClassificationId", "Materials");
        migrationBuilder.DropIndex("IX_Materials_UnitId", "Materials");
        migrationBuilder.DropColumn("ClassificationId", "Materials");
        migrationBuilder.DropColumn("UnitId", "Materials");
        migrationBuilder.DropTable("MaterialClassifications");
        migrationBuilder.DropTable("MaterialUnits");
    }
}
