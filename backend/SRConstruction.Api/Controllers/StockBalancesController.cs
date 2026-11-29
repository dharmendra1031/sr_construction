using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/stock/balances")]
public sealed class StockBalancesController(ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    // Company-wide scope only. Read the stock and transit balances in the same
    // transaction so a concurrent receipt cannot be counted twice or missed.
    [HttpGet("company-value")]
    public async Task<ActionResult<CompanyInventoryValueResponse>> CompanyValue(
        [FromQuery] int? materialId, CancellationToken cancellationToken)
    {
        if (materialId is <= 0) return BadRequest("Invalid material filter.");
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var siteIds = await db.Sites.AsNoTracking().Select(x => x.Id).ToArrayAsync(cancellationToken);
        var warehouseIds = await db.Warehouses.AsNoTracking().Select(x => x.Id).ToArrayAsync(cancellationToken);
        var positions = await stock.ReadBalancesAsync(siteIds,
            materialId is int mid ? [mid] : null, cancellationToken, warehouseIds);
        var siteValue = positions.Where(x => x.Key.SiteId.HasValue).Sum(x => x.Value.Value);
        var warehouseValue = positions.Where(x => x.Key.WarehouseId.HasValue).Sum(x => x.Value.Value);
        var transfers = db.MaterialTransfers.AsNoTracking();
        if (materialId.HasValue) transfers = transfers.Where(x => x.MaterialId == materialId.Value);
        var pending = await transfers.Where(x => x.RemainingQuantity > 0)
            .Select(x => x.RemainingValue).ToListAsync(cancellationToken);
        var losses = db.MaterialTransferEvents.AsNoTracking().Where(x => x.Kind != "Received");
        if (materialId.HasValue) losses = losses.Where(x => x.Transfer.MaterialId == materialId.Value);
        var lossValues = await losses.Select(x => x.Value).ToListAsync(cancellationToken);
        var result = new CompanyInventoryValueResponse(siteValue, warehouseValue, pending.Sum(),
            siteValue + warehouseValue + pending.Sum(), lossValues.Sum(), pending.Count, DateTime.UtcNow);
        await transaction.CommitAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<SiteStockBalanceResponse>>> List(
        [FromQuery] int? projectId, [FromQuery] int? siteId,
        [FromQuery] int? materialId, [FromQuery] int? warehouseId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
            projectId is <= 0 || siteId is <= 0 || materialId is <= 0 || warehouseId is <= 0 ||
            (warehouseId.HasValue && (siteId.HasValue || projectId.HasValue)))
            return BadRequest("Invalid filter or pagination.");

        // Keep the page keys and all stock events consistent while another user
        // posts a receipt, issue or transfer. Use the same isolation as CompanyValue.
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var openingQuery = db.OpeningStockEntries.AsNoTracking();
        var receiptQuery = db.PurchaseInvoiceLines.AsNoTracking()
            .Where(x => x.PurchaseInvoice.Receipt != null);

        if (projectId.HasValue)
        {
            openingQuery = openingQuery.Where(x => x.Site != null && x.Site.ProjectId == projectId.Value);
            receiptQuery = receiptQuery.Where(x =>
                x.PurchaseInvoice.Site != null && x.PurchaseInvoice.Site.ProjectId == projectId.Value);
        }
        if (siteId.HasValue)
        {
            openingQuery = openingQuery.Where(x => x.SiteId == siteId.Value);
            receiptQuery = receiptQuery.Where(x => x.PurchaseInvoice.SiteId == siteId.Value);
        }
        if (warehouseId.HasValue)
        {
            openingQuery = openingQuery.Where(x => x.WarehouseId == warehouseId.Value);
            receiptQuery = receiptQuery.Where(x => x.PurchaseInvoice.WarehouseId == warehouseId.Value);
        }
        if (materialId.HasValue)
        {
            openingQuery = openingQuery.Where(x => x.MaterialId == materialId.Value);
            receiptQuery = receiptQuery.Where(x => x.MaterialId == materialId.Value);
        }

        var keys = openingQuery.Select(x => new { x.SiteId, x.WarehouseId, x.MaterialId })
            .Union(receiptQuery.Select(x => new
            {
                SiteId = x.PurchaseInvoice.SiteId,
                WarehouseId = x.PurchaseInvoice.WarehouseId,
                x.MaterialId
            }));
        var incoming = db.MaterialTransferEvents.AsNoTracking().Where(x => x.Kind == "Received");
        if (projectId.HasValue)
            incoming = incoming.Where(x => x.Transfer.ToSite != null && x.Transfer.ToSite.ProjectId == projectId.Value);
        if (siteId.HasValue) incoming = incoming.Where(x => x.Transfer.ToSiteId == siteId.Value);
        if (warehouseId.HasValue) incoming = incoming.Where(x => x.Transfer.ToWarehouseId == warehouseId.Value);
        if (materialId.HasValue) incoming = incoming.Where(x => x.Transfer.MaterialId == materialId.Value);
        keys = keys.Union(incoming.Select(x => new
        {
            SiteId = x.Transfer.ToSiteId, WarehouseId = x.Transfer.ToWarehouseId, x.Transfer.MaterialId
        }));
        var total = await keys.CountAsync(cancellationToken);
        var pageKeys = await keys.OrderBy(x => x.SiteId).ThenBy(x => x.WarehouseId).ThenBy(x => x.MaterialId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        if (pageKeys.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return Ok(new PagedResult<SiteStockBalanceResponse>(
                [], total, page, pageSize));
        }

        var siteIds = pageKeys.Where(x => x.SiteId.HasValue).Select(x => x.SiteId!.Value).Distinct().ToArray();
        var warehouseIds = pageKeys.Where(x => x.WarehouseId.HasValue).Select(x => x.WarehouseId!.Value).Distinct().ToArray();
        var materialIds = pageKeys.Select(x => x.MaterialId).Distinct().ToArray();

        var positions = await stock.ReadBalancesAsync(siteIds, materialIds, cancellationToken, warehouseIds);
        var sites = await db.Sites.AsNoTracking().Include(x => x.Project)
            .Where(x => siteIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var warehouses = await db.Warehouses.AsNoTracking()
            .Where(x => warehouseIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        var materials = await db.Materials.AsNoTracking()
            .Where(x => materialIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var balances = pageKeys.Select(key =>
        {
            var position = positions[(key.SiteId, key.WarehouseId, key.MaterialId)];
            var qty = position.Quantity;
            var average = position.AverageCost;
            var site = key.SiteId is int sid ? sites[sid] : null;
            var warehouse = key.WarehouseId is int wid ? warehouses[wid] : null;
            var material = materials[key.MaterialId];

            return new SiteStockBalanceResponse(
                position.SourceId!.Value,
                key.SiteId, site?.Name, site?.ProjectId, site?.Project.Name,
                key.MaterialId, material.Code, material.Name, material.Unit,
                qty, decimal.Round(average, 2, MidpointRounding.AwayFromZero),
                position.Value,
                material.ReorderLevel, key.WarehouseId, warehouse?.Name);
        }).ToList();

        await transaction.CommitAsync(cancellationToken);
        return Ok(new PagedResult<SiteStockBalanceResponse>(
            balances, total, page, pageSize));
    }
}
