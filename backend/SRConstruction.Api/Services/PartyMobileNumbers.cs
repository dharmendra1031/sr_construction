using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Services;

internal static partial class PartyMobileNumbers
{
    public const string InvalidMessage = "Enter a 10-digit Indian mobile number starting with 6, 7, 8 or 9.";
    public const string DuplicateMessage = "This mobile number is already used by a customer or supplier.";
    public const string NonEmptyFilter = "[Phone] <> ''";

    [GeneratedRegex(@"\A(?:\+91[ -]*)?[6-9](?:[ -]*[0-9]){9}\z")]
    private static partial Regex MobileFormat();

    public static bool TryNormalize(string? value, out string phone)
    {
        var text = value?.Trim(' ') ?? "";
        phone = "";
        if (text.Length == 0)
            return true;
        if (!MobileFormat().IsMatch(text))
            return false;

        phone = text.Replace(" ", "").Replace("-", "")[^10..];
        return true;
    }

    public static async Task<IDbContextTransaction?> LockAsync(
        ConstructionDbContext db, string phone, CancellationToken cancellationToken, string master)
    {
        if (!db.Database.IsSqlServer())
            return null;

        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await new StockPostingService(db).LockAsync("SRMaster:" + master, cancellationToken);
            if (phone.Length == 0) return transaction;
            // A shared lock serializes customer and supplier writes for the same number.
            var resource = $"SRPartyMobile:{phone}";
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @result int;
                EXEC @result = sp_getapplock
                    @Resource = {resource}, @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0 THROW 50001, 'Mobile number lock unavailable.', 1;
                """, cancellationToken);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public static async Task<bool> ExistsAsync(ConstructionDbContext db, string phone,
        int? customerId, int? supplierId, CancellationToken cancellationToken) =>
        phone.Length > 0 &&
        (await db.Customers.AnyAsync(x => x.Phone == phone && x.Id != customerId, cancellationToken) ||
         await db.Suppliers.AnyAsync(x => x.Phone == phone && x.Id != supplierId, cancellationToken));
}
