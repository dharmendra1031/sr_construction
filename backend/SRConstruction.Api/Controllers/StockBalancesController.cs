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
    [HttpGet]
    public async Task<ActionResult<PagedResult<SiteStockBalanceResponse>>> List(
        [FromQuery] int? projectId, [FromQuery] int? siteId,
        [FromQuery] int? materialId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 ||
            projectId is <= 0 || siteId is <= 0 || materialId is <= 0)
            return BadRequest("Invalid filter or pagination.");

        var openingQuery = db.OpeningStockEntries.AsNoTracking();
        var receiptQuery = db.PurchaseInvoiceLines.AsNoTracking()
            .Where(x => x.PurchaseInvoice.Receipt != null);

        if (projectId.HasValue)
        {
            openingQuery = openingQuery.Where(x => x.Site.ProjectId == projectId.Value);
            receiptQuery = receiptQuery.Where(x =>
                x.PurchaseInvoice.Site.ProjectId == projectId.Value);
        }
        if (siteId.HasValue)
        {
            openingQuery = openingQuery.Where(x => x.SiteId == siteId.Value);
            receiptQuery = receiptQuery.Where(x => x.PurchaseInvoice.SiteId == siteId.Value);
        }
        if (materialId.HasValue)
        {
            openingQuery = openingQuery.Where(x => x.MaterialId == materialId.Value);
            receiptQuery = receiptQuery.Where(x => x.MaterialId == materialId.Value);
        }

        var keys = openingQuery.Select(x => new { x.SiteId, x.MaterialId })
            .Union(receiptQuery.Select(x => new
            {
                SiteId = x.PurchaseInvoice.SiteId,
                x.MaterialId
            }));
        var total = await keys.CountAsync(cancellationToken);
        var pageKeys = await keys.OrderBy(x => x.SiteId).ThenBy(x => x.MaterialId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        if (pageKeys.Count == 0)
            return Ok(new PagedResult<SiteStockBalanceResponse>(
                [], total, page, pageSize));

        var siteIds = pageKeys.Select(x => x.SiteId).Distinct().ToArray();
        var materialIds = pageKeys.Select(x => x.MaterialId).Distinct().ToArray();

        var positions = await stock.ReadBalancesAsync(siteIds, materialIds, cancellationToken);
        var sites = await db.Sites.AsNoTracking().Include(x => x.Project)
            .Where(x => siteIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var materials = await db.Materials.AsNoTracking()
            .Where(x => materialIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var balances = pageKeys.Select(key =>
        {
            var position = positions[(key.SiteId, key.MaterialId)];
            var qty = position.Quantity;
            var average = position.AverageCost;
            var site = sites[key.SiteId];
            var material = materials[key.MaterialId];

            return new SiteStockBalanceResponse(
                position.SourceId!.Value,
                key.SiteId, site.Name, site.ProjectId, site.Project.Name,
                key.MaterialId, material.Code, material.Name, material.Unit,
                qty, decimal.Round(average, 2, MidpointRounding.AwayFromZero),
                decimal.Round(qty * average, 2, MidpointRounding.AwayFromZero),
                material.ReorderLevel);
        }).ToList();

        return Ok(new PagedResult<SiteStockBalanceResponse>(
            balances, total, page, pageSize));
    }
}
