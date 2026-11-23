using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
[Migration("20261123000100_AddUniquePartyMobileNumbers")]
public sealed class AddUniquePartyMobileNumbers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DECLARE @normalized TABLE (
                PartyType char(1) NOT NULL, Id int NOT NULL, Phone nvarchar(20) NOT NULL,
                PRIMARY KEY (PartyType, Id)
            );

            INSERT INTO @normalized (PartyType, Id, Phone)
            SELECT PartyType, Id, CASE
                WHEN LEN(Number) = 10
                    AND Number COLLATE Latin1_General_100_BIN2 LIKE '[6-9]%'
                    AND Number COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9]%'
                THEN Number
                ELSE LTRIM(RTRIM(Phone))
            END
            FROM (
                SELECT 'C' AS PartyType, Id, Phone FROM dbo.Customers
                UNION ALL
                SELECT 'S', Id, Phone FROM dbo.Suppliers
            ) AS parties
            CROSS APPLY (VALUES (REPLACE(REPLACE(Phone, ' ', ''), '-', ''))) AS compact(Value)
            CROSS APPLY (VALUES (CASE WHEN LEFT(compact.Value, 3) = '+91'
                THEN SUBSTRING(compact.Value, 4, 20) ELSE compact.Value END)) AS local(Number);

            IF EXISTS (
                SELECT Phone FROM @normalized
                WHERE Phone <> ''
                GROUP BY Phone HAVING COUNT(*) > 1
            )
                THROW 51010, 'Duplicate customer/supplier mobile numbers must be corrected before migration.', 1;

            UPDATE c SET Phone = n.Phone
            FROM dbo.Customers AS c INNER JOIN @normalized AS n ON n.PartyType = 'C' AND n.Id = c.Id
            WHERE c.Phone <> n.Phone;

            UPDATE s SET Phone = n.Phone
            FROM dbo.Suppliers AS s INNER JOIN @normalized AS n ON n.PartyType = 'S' AND n.Id = s.Id
            WHERE s.Phone <> n.Phone;
            """);

        migrationBuilder.CreateIndex("IX_Customers_Phone", "Customers", "Phone",
            unique: true, filter: "[Phone] <> ''");
        migrationBuilder.CreateIndex("IX_Suppliers_Phone", "Suppliers", "Phone",
            unique: true, filter: "[Phone] <> ''");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_Customers_Phone", "Customers");
        migrationBuilder.DropIndex("IX_Suppliers_Phone", "Suppliers");
    }
}
