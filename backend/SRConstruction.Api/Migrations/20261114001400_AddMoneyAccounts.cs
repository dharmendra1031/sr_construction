using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261114001400_AddMoneyAccounts")]
public partial class AddMoneyAccounts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MoneyAccounts",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Type = table.Column<int>(type: "int", nullable: false),
                BankName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                AccountLast4 = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                OpeningDate = table.Column<DateOnly>(type: "date", nullable: false),
                OpeningBalance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MoneyAccounts", x => x.Id);
                table.CheckConstraint("CK_MoneyAccounts_Type", "[Type] IN (1,2)");
                table.CheckConstraint("CK_MoneyAccounts_OpeningBalance", "[OpeningBalance] >= 0");
                table.ForeignKey("FK_MoneyAccounts_AspNetUsers_CreatedByUserId",
                    x => x.CreatedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateTable(
            name: "MoneyTransfers",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                FromAccountId = table.Column<int>(type: "int", nullable: false),
                ToAccountId = table.Column<int>(type: "int", nullable: false),
                Reference = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                TransferDate = table.Column<DateOnly>(type: "date", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Notes = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                PostedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PostedByUserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MoneyTransfers", x => x.Id);
                table.CheckConstraint("CK_MoneyTransfers_DifferentAccounts",
                    "[FromAccountId] <> [ToAccountId]");
                table.CheckConstraint("CK_MoneyTransfers_Amount", "[Amount] > 0");
                table.ForeignKey("FK_MoneyTransfers_MoneyAccounts_FromAccountId",
                    x => x.FromAccountId, "MoneyAccounts", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_MoneyTransfers_MoneyAccounts_ToAccountId",
                    x => x.ToAccountId, "MoneyAccounts", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_MoneyTransfers_AspNetUsers_PostedByUserId",
                    x => x.PostedByUserId, "AspNetUsers", "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_MoneyAccounts_Code",
            "MoneyAccounts", "Code", unique: true);
        migrationBuilder.CreateIndex("IX_MoneyAccounts_CreatedByUserId",
            "MoneyAccounts", "CreatedByUserId");
        migrationBuilder.CreateIndex("IX_MoneyTransfers_Reference",
            "MoneyTransfers", "Reference", unique: true);
        migrationBuilder.CreateIndex("IX_MoneyTransfers_FromAccountId",
            "MoneyTransfers", "FromAccountId");
        migrationBuilder.CreateIndex("IX_MoneyTransfers_ToAccountId",
            "MoneyTransfers", "ToAccountId");
        migrationBuilder.CreateIndex("IX_MoneyTransfers_PostedByUserId",
            "MoneyTransfers", "PostedByUserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("MoneyTransfers");
        migrationBuilder.DropTable("MoneyAccounts");
    }
}
