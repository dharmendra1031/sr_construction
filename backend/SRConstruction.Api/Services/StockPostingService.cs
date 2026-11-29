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

    public Task LockWarehouseStockAsync(int warehouseId, int materialId, CancellationToken cancellationToken) =>
        LockAsync($"SRWarehouseStock:{warehouseId}:{materialId}", cancellationToken);

    public Task LockLocationAsync(int? siteId, int? warehouseId, int materialId, CancellationToken cancellationToken) =>
        siteId is int sid && warehouseId is null ? LockStockAsync(sid, materialId, cancellationToken) :
        warehouseId is int wid && siteId is null ? LockWarehouseStockAsync(wid, materialId, cancellationToken) :
        throw new ArgumentException("Exactly one stock location is required.");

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

        var balances = await ReadBalancesAsync([siteId], [materialId], cancellationToken);
        if (!balances.TryGetValue((siteId, null, materialId), out var balance) ||
            balance.SourceId is null)
            return null;

        return (site, material, balance.Quantity);
    }

    public sealed record StockPosition(int? SourceId, decimal Quantity, decimal AverageCost);

    // Single balance calculation for posting, valuation and closing.
    // A null material filter means all materials at the requested sites.
    public async Task<Dictionary<(int? SiteId, int? WarehouseId, int MaterialId), StockPosition>>
        ReadBalancesAsync(int[] siteIds, int[]? materialIds, CancellationToken cancellationToken, int[]? warehouseIds = null)
    {
        warehouseIds ??= [];
        var openingsQuery = db.OpeningStockEntries.AsNoTracking()
            .Where(x => (x.SiteId.HasValue && siteIds.Contains(x.SiteId.Value)) ||
                        (x.WarehouseId.HasValue && warehouseIds.Contains(x.WarehouseId.Value)));
        var receiptsQuery = db.PurchaseInvoiceLines.AsNoTracking()
            .Where(x => x.PurchaseInvoice.Receipt != null &&
                        ((x.PurchaseInvoice.SiteId.HasValue && siteIds.Contains(x.PurchaseInvoice.SiteId.Value)) ||
                        (x.PurchaseInvoice.WarehouseId.HasValue && warehouseIds.Contains(x.PurchaseInvoice.WarehouseId.Value))));
        var returnsQuery = db.PurchaseReturns.AsNoTracking()
            .Where(x => (x.Line.PurchaseInvoice.SiteId.HasValue && siteIds.Contains(x.Line.PurchaseInvoice.SiteId.Value)) ||
                        (x.Line.PurchaseInvoice.WarehouseId.HasValue && warehouseIds.Contains(x.Line.PurchaseInvoice.WarehouseId.Value)));
        var movementsQuery = db.StockMovements.AsNoTracking()
            .Where(x => siteIds.Contains(x.SiteId));
        if (materialIds is not null)
        {
            openingsQuery = openingsQuery.Where(x => materialIds.Contains(x.MaterialId));
            receiptsQuery = receiptsQuery.Where(x => materialIds.Contains(x.MaterialId));
            returnsQuery = returnsQuery.Where(x => materialIds.Contains(x.Line.MaterialId));
            movementsQuery = movementsQuery.Where(x => materialIds.Contains(x.MaterialId));
        }

        var openings = await openingsQuery
            .Select(x => new { x.Id, x.SiteId, x.WarehouseId, x.MaterialId, x.Quantity, x.UnitCost })
            .ToListAsync(cancellationToken);
        var receipts = await receiptsQuery
            .Select(x => new { x.Id, x.PurchaseInvoice.SiteId, x.PurchaseInvoice.WarehouseId, x.MaterialId, x.Quantity, x.UnitPrice })
            .ToListAsync(cancellationToken);
        var returns = await returnsQuery
            .Select(x => new { x.Line.PurchaseInvoice.SiteId, x.Line.PurchaseInvoice.WarehouseId, x.Line.MaterialId, x.Quantity, x.Amount })
            .ToListAsync(cancellationToken);
        var movements = await movementsQuery
            .Select(x => new { x.SiteId, x.MaterialId, x.QuantityChange })
            .ToListAsync(cancellationToken);

        var openingMap = openings.ToDictionary(x => (x.SiteId, x.WarehouseId, x.MaterialId));
        var receiptMap = receipts.GroupBy(x => (x.SiteId, x.WarehouseId, x.MaterialId))
            .ToDictionary(x => x.Key, x => new
            {
                Id = x.Min(y => y.Id),
                Quantity = x.Sum(y => y.Quantity),
                Cost = x.Sum(y => y.Quantity * y.UnitPrice)
            });
        var returnMap = returns.GroupBy(x => (x.SiteId, x.WarehouseId, x.MaterialId))
            .ToDictionary(x => x.Key, x => new
            {
                Quantity = x.Sum(y => y.Quantity),
                Amount = x.Sum(y => y.Amount)
            });
        var movementMap = movements.GroupBy(x => ((int?)x.SiteId, (int?)null, x.MaterialId))
            .ToDictionary(x => x.Key, x => x.Sum(y => y.QuantityChange));

        var keys = openingMap.Keys.Union(receiptMap.Keys)
            .Union(returnMap.Keys).Union(movementMap.Keys);
        var balances = new Dictionary<(int? SiteId, int? WarehouseId, int MaterialId), StockPosition>();
        foreach (var key in keys)
        {
            openingMap.TryGetValue(key, out var opening);
            receiptMap.TryGetValue(key, out var received);
            returnMap.TryGetValue(key, out var returned);
            movementMap.TryGetValue(key, out var movement);
            var acquired = (opening?.Quantity ?? 0) + (received?.Quantity ?? 0) -
                (returned?.Quantity ?? 0);
            var average = acquired == 0 ? 0 :
                ((opening?.Quantity ?? 0) * (opening?.UnitCost ?? 0) +
                 (received?.Cost ?? 0) - (returned?.Amount ?? 0)) / acquired;
            balances.Add(key, new StockPosition(
                opening?.Id ?? received?.Id, acquired + movement, average));
        }

        return balances;
    }

    // Caller holds a serializable transaction. Check each material separately.
    public async Task<bool> HasOutstandingStockAsync(int siteId,
        CancellationToken cancellationToken)
    {
        var balances = await ReadBalancesAsync([siteId], null, cancellationToken);
        return balances.Values.Any(x => x.Quantity != 0m);
    }

    public static int? GetUserId(ClaimsPrincipal user)
    {
        var claim = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) && id > 0 ? id : null;
    }
}
