using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261129000600_GroupMaterialTransferVouchers")]
public sealed class GroupMaterialTransferVouchers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable("MaterialTransferVouchers", table => new
        {
            Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
            RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_MaterialTransferVouchers", x => x.Id));
        migrationBuilder.CreateIndex("IX_MaterialTransferVouchers_RequestId", "MaterialTransferVouchers", "RequestId", unique: true);
        migrationBuilder.AddColumn<int>("VoucherId", "MaterialTransfers", type: "int", nullable: true);
        migrationBuilder.CreateIndex("IX_MaterialTransfers_VoucherId_MaterialId", "MaterialTransfers",
            new[] { "VoucherId", "MaterialId" }, unique: true, filter: "[VoucherId] IS NOT NULL");
        migrationBuilder.AddForeignKey("FK_MaterialTransfers_MaterialTransferVouchers_VoucherId",
            "MaterialTransfers", "VoucherId", "MaterialTransferVouchers", principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM MaterialTransferVouchers) THROW 51016, 'Preserve transfer voucher grouping before rollback.', 1;");
        migrationBuilder.DropForeignKey("FK_MaterialTransfers_MaterialTransferVouchers_VoucherId", "MaterialTransfers");
        migrationBuilder.DropIndex("IX_MaterialTransfers_VoucherId_MaterialId", "MaterialTransfers");
        migrationBuilder.DropColumn("VoucherId", "MaterialTransfers");
        migrationBuilder.DropTable("MaterialTransferVouchers");
    }
}
