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

    public async Task<(Site Site, Material Material, StockPosition Balance)?>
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

        return (site, material, balance);
    }

    public sealed record StockPosition(int? SourceId, decimal Quantity, decimal AverageCost)
    {
        public decimal Value => Money(Quantity * AverageCost);
        public decimal CostOf(decimal quantity) => Money(Value * quantity / Quantity);
    }

    public static decimal Money(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private sealed record StockEvent(int Id, int? SiteId, int? WarehouseId, int MaterialId,
        DateTime Time, int Kind, decimal Quantity, decimal Cost);

    // Preserve the old acquisition-average calculation until a transfer or costed issue occurs.
    // From that point use the actual remaining value and replay subsequent postings.
    // Transfers and newly posted issues carry a fixed amount, not a revalued historical cost.
    private static StockPosition CalculatePosition(IEnumerable<StockEvent> entries)
    {
        decimal acquired = 0, acquisitionCost = 0, quantity = 0, value = 0, average = 0;
        bool costed = false;
        int? sourceId = null;
        foreach (var entry in entries.OrderBy(x => x.Time).ThenBy(x => x.Kind).ThenBy(x => x.Id))
        {
            if (entry.Kind is 1 or 2 or 6) sourceId ??= entry.Id;
            if (!costed && entry.Kind < 5)
            {
                if (entry.Kind != 4)
                {
                    acquired += entry.Quantity;
                    acquisitionCost += entry.Cost;
                }
                quantity += entry.Quantity;
                average = acquired == 0 ? 0 : acquisitionCost / acquired;
                continue;
            }
            if (!costed)
            {
                value = Money(quantity * average);
                costed = true;
            }
            if (entry.Kind >= 5)
                value += entry.Cost;
            else if (entry.Kind is 1 or 2)
                value += Money(entry.Cost);
            else
                value += entry.Quantity == -quantity ? -value : Money(entry.Quantity * average);
            quantity += entry.Quantity;
            if (quantity != 0) average = value / quantity;
            else value = 0;
        }
        return new StockPosition(sourceId, quantity, average);
    }

    public Task<bool> HasPendingTransferAsync(int? siteId, int? warehouseId, CancellationToken cancellationToken) =>
        db.MaterialTransfers.AnyAsync(x => x.RemainingQuantity > 0 &&
            ((x.FromSiteId == siteId && x.FromWarehouseId == warehouseId) ||
             (x.ToSiteId == siteId && x.ToWarehouseId == warehouseId)), cancellationToken);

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
            .Where(x => (x.SiteId.HasValue && siteIds.Contains(x.SiteId.Value)) ||
                        (x.WarehouseId.HasValue && warehouseIds.Contains(x.WarehouseId.Value)));
        if (materialIds is not null)
        {
            openingsQuery = openingsQuery.Where(x => materialIds.Contains(x.MaterialId));
            receiptsQuery = receiptsQuery.Where(x => materialIds.Contains(x.MaterialId));
            returnsQuery = returnsQuery.Where(x => materialIds.Contains(x.Line.MaterialId));
            movementsQuery = movementsQuery.Where(x => materialIds.Contains(x.MaterialId));
        }

        var dispatchQuery = db.MaterialTransfers.AsNoTracking().Where(x =>
            (x.FromSiteId.HasValue && siteIds.Contains(x.FromSiteId.Value)) ||
            (x.FromWarehouseId.HasValue && warehouseIds.Contains(x.FromWarehouseId.Value)));
        var incomingQuery = db.MaterialTransferEvents.AsNoTracking().Where(x => x.Kind == "Received" &&
            ((x.Transfer.ToSiteId.HasValue && siteIds.Contains(x.Transfer.ToSiteId.Value)) ||
             (x.Transfer.ToWarehouseId.HasValue && warehouseIds.Contains(x.Transfer.ToWarehouseId.Value))));
        if (materialIds is not null)
        {
            dispatchQuery = dispatchQuery.Where(x => materialIds.Contains(x.MaterialId));
            incomingQuery = incomingQuery.Where(x => materialIds.Contains(x.Transfer.MaterialId));
        }

        var openings = await openingsQuery
            .Select(x => new { x.Id, x.SiteId, x.WarehouseId, x.MaterialId, x.PostedUtc, x.Quantity, x.UnitCost })
            .ToListAsync(cancellationToken);
        var receipts = await receiptsQuery
            .Select(x => new { x.Id, x.PurchaseInvoice.SiteId, x.PurchaseInvoice.WarehouseId,
                x.MaterialId, x.PurchaseInvoice.Receipt!.ReceivedUtc, x.Quantity, x.UnitPrice })
            .ToListAsync(cancellationToken);
        var returns = await returnsQuery
            .Select(x => new { x.Id, x.Line.PurchaseInvoice.SiteId, x.Line.PurchaseInvoice.WarehouseId,
                x.Line.MaterialId, x.PostedUtc, x.Quantity, x.Amount })
            .ToListAsync(cancellationToken);
        var movements = await movementsQuery
            .Select(x => new { x.Id, x.SiteId, x.WarehouseId, x.MaterialId, x.PostedUtc, x.QuantityChange, x.IssueCost })
            .ToListAsync(cancellationToken);
        var dispatches = await dispatchQuery
            .Select(x => new { x.Id, x.FromSiteId, x.FromWarehouseId, x.MaterialId, x.DispatchedUtc, x.Quantity, x.Value })
            .ToListAsync(cancellationToken);
        var incoming = await incomingQuery
            .Select(x => new { x.Id, x.Transfer.ToSiteId, x.Transfer.ToWarehouseId, x.Transfer.MaterialId,
                x.PostedUtc, x.Quantity, x.Value })
            .ToListAsync(cancellationToken);

        var events = openings.Select(x => new StockEvent(x.Id, x.SiteId, x.WarehouseId, x.MaterialId,
                x.PostedUtc, 1, x.Quantity, x.Quantity * x.UnitCost))
            .Concat(receipts.Select(x => new StockEvent(x.Id, x.SiteId, x.WarehouseId, x.MaterialId,
                x.ReceivedUtc, 2, x.Quantity, x.Quantity * x.UnitPrice)))
            .Concat(returns.Select(x => new StockEvent(x.Id, x.SiteId, x.WarehouseId, x.MaterialId,
                x.PostedUtc, 3, -x.Quantity, -x.Amount)))
            .Concat(movements.Select(x => new StockEvent(x.Id, x.SiteId, x.WarehouseId, x.MaterialId,
                x.PostedUtc, x.IssueCost.HasValue ? 7 : 4, x.QuantityChange, -(x.IssueCost ?? 0))))
            .Concat(dispatches.Select(x => new StockEvent(x.Id, x.FromSiteId, x.FromWarehouseId, x.MaterialId,
                x.DispatchedUtc, 5, -x.Quantity, -x.Value)))
            .Concat(incoming.Select(x => new StockEvent(x.Id, x.ToSiteId, x.ToWarehouseId, x.MaterialId,
                x.PostedUtc, 6, x.Quantity, x.Value)));
        var balances = events.GroupBy(x => (x.SiteId, x.WarehouseId, x.MaterialId))
            .ToDictionary(x => x.Key, CalculatePosition);

        return balances;
    }

    // Caller holds a serializable transaction. Check each material separately.
    public async Task<bool> HasOutstandingStockAsync(int siteId,
        CancellationToken cancellationToken)
    {
        var balances = await ReadBalancesAsync([siteId], null, cancellationToken);
        return balances.Values.Any(x => x.Quantity != 0m) ||
            await HasPendingTransferAsync(siteId, null, cancellationToken);
    }

    public static int? GetUserId(ClaimsPrincipal user)
    {
        var claim = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) && id > 0 ? id : null;
    }
}
