using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261229114200_DirectSupplierCashEntries")]
public sealed class DirectSupplierCashEntries : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SupplierCashEntries",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                SupplierId = table.Column<int>(type: "int", nullable: false),
                MoneyAccountId = table.Column<int>(type: "int", nullable: false),
                Direction = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                EntryDate = table.Column<DateOnly>(type: "date", nullable: false),
                Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Notes = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SupplierCashEntries", x => x.Id);
                table.CheckConstraint("CK_SupplierCashEntries_Amount", "[Amount] > 0");
                table.CheckConstraint("CK_SupplierCashEntries_Direction", "[Direction] IN ('In','Out')");
                table.ForeignKey("FK_SupplierCashEntries_Suppliers_SupplierId", x => x.SupplierId,
                    "Suppliers", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_SupplierCashEntries_MoneyAccounts_MoneyAccountId", x => x.MoneyAccountId,
                    "MoneyAccounts", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_SupplierCashEntries_AspNetUsers_PostedByUserId", x => x.PostedByUserId,
                    "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_SupplierCashEntries_SupplierId", "SupplierCashEntries", "SupplierId");
        migrationBuilder.CreateIndex("IX_SupplierCashEntries_MoneyAccountId", "SupplierCashEntries", "MoneyAccountId");
        migrationBuilder.CreateIndex("IX_SupplierCashEntries_PostedByUserId", "SupplierCashEntries", "PostedByUserId");
        migrationBuilder.CreateIndex("IX_SupplierCashEntries_RequestId", "SupplierCashEntries", "RequestId", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM SupplierCashEntries) THROW 51023, 'Preserve posted supplier cash entries before rollback.', 1;");
        migrationBuilder.DropTable("SupplierCashEntries");
    }
}
