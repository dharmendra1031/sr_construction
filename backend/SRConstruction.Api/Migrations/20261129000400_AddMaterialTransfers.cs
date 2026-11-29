using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261129000400_AddMaterialTransfers")]
public sealed class AddMaterialTransfers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MaterialTransfers",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FromSiteId = table.Column<int>(type: "int", nullable: true),
                FromWarehouseId = table.Column<int>(type: "int", nullable: true),
                ToSiteId = table.Column<int>(type: "int", nullable: true),
                ToWarehouseId = table.Column<int>(type: "int", nullable: true),
                MaterialId = table.Column<int>(type: "int", nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                Value = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                RemainingQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                RemainingValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Unit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Remarks = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                DispatchedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                DispatchedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MaterialTransfers", x => x.Id);
                table.CheckConstraint("CK_MaterialTransfers_Source", "([FromSiteId] IS NOT NULL AND [FromWarehouseId] IS NULL) OR ([FromSiteId] IS NULL AND [FromWarehouseId] IS NOT NULL)");
                table.CheckConstraint("CK_MaterialTransfers_Destination", "([ToSiteId] IS NOT NULL AND [ToWarehouseId] IS NULL) OR ([ToSiteId] IS NULL AND [ToWarehouseId] IS NOT NULL)");
                table.CheckConstraint("CK_MaterialTransfers_Different", "([FromSiteId] IS NULL OR [ToSiteId] IS NULL OR [FromSiteId] <> [ToSiteId]) AND ([FromWarehouseId] IS NULL OR [ToWarehouseId] IS NULL OR [FromWarehouseId] <> [ToWarehouseId])");
                table.CheckConstraint("CK_MaterialTransfers_Quantity", "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([RemainingQuantity] AS decimal(18,3)) >= 0 AND CAST([RemainingQuantity] AS decimal(18,3)) <= CAST([Quantity] AS decimal(18,3))");
                table.CheckConstraint("CK_MaterialTransfers_Value", "CAST([Value] AS decimal(18,2)) >= 0 AND CAST([RemainingValue] AS decimal(18,2)) >= 0 AND CAST([RemainingValue] AS decimal(18,2)) <= CAST([Value] AS decimal(18,2)) AND (CAST([RemainingQuantity] AS decimal(18,3)) > 0 OR CAST([RemainingValue] AS decimal(18,2)) = 0)");
                table.ForeignKey("FK_MaterialTransfers_Sites_FromSiteId", x => x.FromSiteId, "Sites", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_MaterialTransfers_Warehouses_FromWarehouseId", x => x.FromWarehouseId, "Warehouses", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_MaterialTransfers_Sites_ToSiteId", x => x.ToSiteId, "Sites", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_MaterialTransfers_Warehouses_ToWarehouseId", x => x.ToWarehouseId, "Warehouses", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_MaterialTransfers_Materials_MaterialId", x => x.MaterialId, "Materials", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_MaterialTransfers_AspNetUsers_DispatchedByUserId", x => x.DispatchedByUserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_MaterialTransfers_RequestId", "MaterialTransfers", "RequestId", unique: true);
        migrationBuilder.CreateIndex("IX_MaterialTransfers_FromSiteId_MaterialId", "MaterialTransfers", new[] { "FromSiteId", "MaterialId" });
        migrationBuilder.CreateIndex("IX_MaterialTransfers_FromWarehouseId_MaterialId", "MaterialTransfers", new[] { "FromWarehouseId", "MaterialId" });
        migrationBuilder.CreateIndex("IX_MaterialTransfers_ToSiteId_MaterialId", "MaterialTransfers", new[] { "ToSiteId", "MaterialId" });
        migrationBuilder.CreateIndex("IX_MaterialTransfers_ToWarehouseId_MaterialId", "MaterialTransfers", new[] { "ToWarehouseId", "MaterialId" });
        migrationBuilder.CreateIndex("IX_MaterialTransfers_MaterialId", "MaterialTransfers", "MaterialId");
        migrationBuilder.CreateIndex("IX_MaterialTransfers_DispatchedByUserId", "MaterialTransfers", "DispatchedByUserId");

        migrationBuilder.CreateTable(
            name: "MaterialTransferEvents",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                TransferId = table.Column<int>(type: "int", nullable: false),
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Quantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                Value = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Remarks = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MaterialTransferEvents", x => x.Id);
                table.CheckConstraint("CK_MaterialTransferEvents_Kind", "[Kind] IN ('Received','Shortage','Damage')");
                table.CheckConstraint("CK_MaterialTransferEvents_QuantityValue", "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Value] AS decimal(18,2)) >= 0");
                table.ForeignKey("FK_MaterialTransferEvents_MaterialTransfers_TransferId", x => x.TransferId, "MaterialTransfers", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_MaterialTransferEvents_AspNetUsers_PostedByUserId", x => x.PostedByUserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_MaterialTransferEvents_RequestId", "MaterialTransferEvents", "RequestId", unique: true);
        migrationBuilder.CreateIndex("IX_MaterialTransferEvents_TransferId", "MaterialTransferEvents", "TransferId");
        migrationBuilder.CreateIndex("IX_MaterialTransferEvents_PostedByUserId", "MaterialTransferEvents", "PostedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM MaterialTransfers) THROW 51014, 'Posted transfers must be preserved before rollback.', 1;");
        migrationBuilder.DropTable("MaterialTransferEvents");
        migrationBuilder.DropTable("MaterialTransfers");
    }
}
