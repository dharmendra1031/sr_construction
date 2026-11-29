using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/opening-stock")]
public sealed class OpeningStockController(
    ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<OpeningStockResponse>>> List(
        [FromQuery] int? projectId, [FromQuery] int? siteId, [FromQuery] int? warehouseId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 ||
            projectId is <= 0 || siteId is <= 0 || warehouseId is <= 0 ||
            (warehouseId.HasValue && (siteId.HasValue || projectId.HasValue)))
            return BadRequest("Invalid filter or pagination.");

        var query = db.OpeningStockEntries.AsNoTracking();
        if (projectId.HasValue)
            query = query.Where(x => x.Site != null && x.Site.ProjectId == projectId.Value);
        if (siteId.HasValue)
            query = query.Where(x => x.SiteId == siteId.Value);

        if (warehouseId.HasValue)
            query = query.Where(x => x.WarehouseId == warehouseId.Value);

        var total = await query.CountAsync(cancellationToken);
        var entries = await query
            .Include(x => x.Site).ThenInclude(x => x!.Project)
            .Include(x => x.Warehouse)
            .Include(x => x.Material)
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<OpeningStockResponse>(
            entries.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OpeningStockResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var entry = await db.OpeningStockEntries.AsNoTracking()
            .Include(x => x.Site).ThenInclude(x => x!.Project)
            .Include(x => x.Warehouse)
            .Include(x => x.Material)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        return entry is null ? NotFound() : Ok(Map(entry));
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost]
    public async Task<ActionResult<OpeningStockResponse>> Create(
        OpeningStockRequest request, CancellationToken cancellationToken)
    {
        if (request.SiteId.HasValue == request.WarehouseId.HasValue)
            return BadRequest("Select exactly one site or warehouse.");
        if (decimal.Round(request.Quantity, 3) != request.Quantity ||
            decimal.Round(request.UnitCost, 2) != request.UnitCost)
            return BadRequest("Quantity supports three decimals and unit cost supports two.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        Site? site = null;
        Warehouse? warehouse = null;
        if (request.SiteId is int siteId)
        {
            await stock.LockStockAsync(siteId, request.MaterialId, cancellationToken);
            site = await db.Sites.AsNoTracking().Include(x => x.Project)
                .FirstOrDefaultAsync(x => x.Id == siteId, cancellationToken);
            if (site is null) return BadRequest("Site does not exist.");
            if (!site.IsActive || !site.Project.IsActive) return Conflict("Site and project must be active.");
        }
        else if (request.WarehouseId is int warehouseId)
        {
            await stock.LockWarehouseStockAsync(warehouseId, request.MaterialId, cancellationToken);
            warehouse = await db.Warehouses.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == warehouseId, cancellationToken);
            if (warehouse is null) return BadRequest("Warehouse does not exist.");
            if (!warehouse.IsActive) return Conflict("Warehouse must be active.");
        }

        var material = await db.Materials.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.MaterialId, cancellationToken);
        if (material is null)
            return BadRequest("Material does not exist.");
        if (!material.IsActive)
            return Conflict("Material must be active.");

        if (await db.OpeningStockEntries.AnyAsync(
                x => x.SiteId == request.SiteId && x.WarehouseId == request.WarehouseId &&
                     x.MaterialId == request.MaterialId, cancellationToken))
            return Conflict("Opening stock already posted for this location and material.");

        if (await db.PurchaseInvoiceLines.AnyAsync(
                x => x.PurchaseInvoice.SiteId == request.SiteId && x.PurchaseInvoice.WarehouseId == request.WarehouseId &&
                     x.MaterialId == request.MaterialId &&
                     x.PurchaseInvoice.Receipt != null, cancellationToken) ||
            (request.SiteId.HasValue && await db.StockMovements.AnyAsync(
                x => x.SiteId == request.SiteId &&
                     x.MaterialId == request.MaterialId, cancellationToken)))
            return Conflict("Opening stock cannot be posted after site stock movements.");

        if (await db.MaterialTransfers.AnyAsync(x => x.MaterialId == request.MaterialId &&
                ((x.FromSiteId == request.SiteId && x.FromWarehouseId == request.WarehouseId) ||
                 (x.ToSiteId == request.SiteId && x.ToWarehouseId == request.WarehouseId)), cancellationToken))
            return Conflict("Opening stock cannot be posted after a material transfer.");

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var entry = new OpeningStockEntry
        {
            SiteId = request.SiteId,
            WarehouseId = request.WarehouseId,
            MaterialId = request.MaterialId,
            Quantity = request.Quantity,
            UnitCost = request.UnitCost,
            PostedByUserId = userId,
            PostedUtc = DateTime.UtcNow
        };
        db.OpeningStockEntries.Add(entry);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Opening stock already posted for this location and material.");
        }

        entry.Site = site;
        entry.Warehouse = warehouse;
        entry.Material = material;
        return CreatedAtAction(nameof(Get), new { id = entry.Id }, Map(entry));
    }

    private static OpeningStockResponse Map(OpeningStockEntry entry) =>
        new(entry.Id, entry.SiteId, entry.Site?.Name, entry.Site?.ProjectId,
            entry.Site?.Project.Name, entry.MaterialId, entry.Material.Name,
            entry.Material.Unit, entry.Quantity, entry.UnitCost,
            decimal.Round(entry.Quantity * entry.UnitCost, 2, MidpointRounding.AwayFromZero), entry.PostedUtc, entry.WarehouseId, entry.Warehouse?.Name);
}
