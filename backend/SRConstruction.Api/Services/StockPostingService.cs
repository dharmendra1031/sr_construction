using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Services;

public sealed class StockPostingService(ConstructionDbContext db)
{
    public async Task LockAsync(string resource, CancellationToken cancellationToken)
    {
        if (!db.Database.IsSqlServer())
            return;

        await db.Database.ExecuteSqlInterpolatedAsync($@"
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = {resource}, @LockMode = 'Exclusive',
                @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @result < 0 THROW 50001, 'Posting lock unavailable.', 1;",
            cancellationToken);
    }

    public Task LockStockAsync(int siteId, int materialId,
        CancellationToken cancellationToken) =>
        LockAsync($"SRStock:{siteId}:{materialId}", cancellationToken);

    public Task LockInvoiceAsync(int invoiceId, CancellationToken cancellationToken) =>
        LockAsync($"SRPurchase:{invoiceId}", cancellationToken);

    public async Task<(Site Site, Material Material, decimal Quantity)?>
        ReadBalanceForUpdateAsync(int siteId, int materialId,
            CancellationToken cancellationToken)
    {
        // Call inside a transaction. The app lock protects both receipt-only
        // and opening-stock rows from concurrent issue/adjustment posting.
        await LockStockAsync(siteId, materialId, cancellationToken);

        var site = await db.Sites.AsNoTracking().Include(x => x.Project)
            .FirstOrDefaultAsync(x => x.Id == siteId, cancellationToken);
        var material = await db.Materials.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == materialId, cancellationToken);
        if (site is null || material is null)
            return null;

        var opening = await db.OpeningStockEntries.AsNoTracking()
            .Where(x => x.SiteId == siteId && x.MaterialId == materialId)
            .Select(x => (decimal?)x.Quantity)
            .FirstOrDefaultAsync(cancellationToken);
        var receipts = await db.PurchaseInvoiceLines.AsNoTracking()
            .Where(x => x.PurchaseInvoice.SiteId == siteId &&
                        x.MaterialId == materialId &&
                        x.PurchaseInvoice.Receipt != null)
            .Select(x => x.Quantity).ToListAsync(cancellationToken);
        if (!opening.HasValue && receipts.Count == 0)
            return null;

        var returned = await db.PurchaseReturns.AsNoTracking()
            .Where(x => x.Line.PurchaseInvoice.SiteId == siteId &&
                        x.Line.MaterialId == materialId)
            .Select(x => x.Quantity).ToListAsync(cancellationToken);

        var movements = await db.StockMovements.AsNoTracking()
            .Where(x => x.SiteId == siteId && x.MaterialId == materialId)
            .Select(x => x.QuantityChange).ToListAsync(cancellationToken);

        return (site, material, (opening ?? 0) + receipts.Sum() - returned.Sum() + movements.Sum());
    }

    // Use the same posted sources as ReadBalanceForUpdateAsync. Check every
    // material separately; positive and negative quantities must not cancel.
    // The caller holds a serializable transaction while closing the site.
    public async Task<bool> HasOutstandingStockAsync(int siteId,
        CancellationToken cancellationToken)
    {
        var openings = await db.OpeningStockEntries.AsNoTracking()
            .Where(x => x.SiteId == siteId)
            .Select(x => new { x.MaterialId, Quantity = x.Quantity })
            .ToListAsync(cancellationToken);
        var receipts = await db.PurchaseInvoiceLines.AsNoTracking()
            .Where(x => x.PurchaseInvoice.SiteId == siteId &&
                        x.PurchaseInvoice.Receipt != null)
            .Select(x => new { x.MaterialId, Quantity = x.Quantity })
            .ToListAsync(cancellationToken);
        var returns = await db.PurchaseReturns.AsNoTracking()
            .Where(x => x.Line.PurchaseInvoice.SiteId == siteId)
            .Select(x => new { x.Line.MaterialId, Quantity = -x.Quantity })
            .ToListAsync(cancellationToken);
        var movements = await db.StockMovements.AsNoTracking()
            .Where(x => x.SiteId == siteId)
            .Select(x => new { x.MaterialId, Quantity = x.QuantityChange })
            .ToListAsync(cancellationToken);

        return openings.Concat(receipts).Concat(returns).Concat(movements)
            .GroupBy(x => x.MaterialId)
            .Any(group => group.Sum(x => x.Quantity) != 0m);
    }

    public static int? GetUserId(ClaimsPrincipal user)
    {
        var claim = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) && id > 0 ? id : null;
    }
}
