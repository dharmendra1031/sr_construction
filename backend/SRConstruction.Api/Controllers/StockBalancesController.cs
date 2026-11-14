using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/stock/balances")]
public sealed class StockBalancesController(ConstructionDbContext db) : ControllerBase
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

        // Each stock balance combines opening stock with posted adjustments and issues.
        var query = db.OpeningStockEntries.AsNoTracking();
        if (projectId.HasValue)
            query = query.Where(x => x.Site.ProjectId == projectId.Value);
        if (siteId.HasValue)
            query = query.Where(x => x.SiteId == siteId.Value);
        if (materialId.HasValue)
            query = query.Where(x => x.MaterialId == materialId.Value);

        var total = await query.CountAsync(cancellationToken);
        var entries = await query
            .Include(x => x.Site).ThenInclude(x => x.Project)
            .Include(x => x.Material)
            .OrderBy(x => x.SiteId).ThenBy(x => x.MaterialId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        var siteIds = entries.Select(x => x.SiteId).Distinct().ToArray();
        var materialIds = entries.Select(x => x.MaterialId).Distinct().ToArray();
        var movementRows = await db.StockMovements.AsNoTracking()
            .Where(x => siteIds.Contains(x.SiteId) &&
                        materialIds.Contains(x.MaterialId))
            .Select(x => new { x.SiteId, x.MaterialId, x.QuantityChange })
            .ToListAsync(cancellationToken);
        var changes = movementRows
            .GroupBy(x => (x.SiteId, x.MaterialId))
            .ToDictionary(x => x.Key, x => x.Sum(m => m.QuantityChange));

        var balances = entries.Select(x =>
        {
            changes.TryGetValue((x.SiteId, x.MaterialId), out var change);
            var quantity = x.Quantity + change;
            return new SiteStockBalanceResponse(
                x.Id, x.SiteId, x.Site.Name, x.Site.ProjectId, x.Site.Project.Name,
                x.MaterialId, x.Material.Code, x.Material.Name, x.Material.Unit,
                quantity, x.UnitCost,
                decimal.Round(quantity * x.UnitCost, 2, MidpointRounding.AwayFromZero));
        }).ToList();
        return Ok(new PagedResult<SiteStockBalanceResponse>(
            balances, total, page, pageSize));
    }
}
