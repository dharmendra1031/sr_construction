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

    [HttpGet("vouchers")]
    public async Task<ActionResult<PagedResult<OpeningStockVoucherResponse>>> ListVouchers(
        [FromQuery] int? projectId, [FromQuery] int? siteId, [FromQuery] int? warehouseId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
            projectId is <= 0 || siteId is <= 0 || warehouseId is <= 0 ||
            (warehouseId.HasValue && (siteId.HasValue || projectId.HasValue)))
            return BadRequest("Invalid filter or pagination.");
        var all = db.OpeningStockEntries.AsNoTracking();
        var roots = all.Where(x => x.VoucherId == null);
        if (projectId.HasValue) roots = roots.Where(x => x.Site != null && x.Site.ProjectId == projectId);
        if (siteId.HasValue) roots = roots.Where(x => x.SiteId == siteId);
        if (warehouseId.HasValue) roots = roots.Where(x => x.WarehouseId == warehouseId);
        var total = await roots.CountAsync(cancellationToken);
        var ids = await roots.OrderByDescending(x => x.Id).Skip((page - 1) * pageSize)
            .Take(pageSize).Select(x => x.Id).ToListAsync(cancellationToken);
        var rows = await Details(all.Where(x => ids.Contains(x.Id) ||
            (x.VoucherId.HasValue && ids.Contains(x.VoucherId.Value)))).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var groups = rows.ToLookup(x => x.VoucherId ?? x.Id);
        return Ok(new PagedResult<OpeningStockVoucherResponse>(
            ids.Select(id => Voucher(groups[id].ToList())).ToList(), total, page, pageSize));
    }

    [HttpGet("vouchers/{id:int}")]
    public async Task<ActionResult<OpeningStockVoucherResponse>> GetVoucher(int id, CancellationToken cancellationToken)
    {
        var rows = await ReadVoucher(id, cancellationToken);
        return rows.Count == 0 || rows[0].Id != id || rows[0].VoucherId != null ? NotFound() : Ok(Voucher(rows));
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost]
    public async Task<ActionResult<OpeningStockResponse>> Create(OpeningStockRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty) return BadRequest("Request ID must not be empty.");
        var (error, rows, replay) = await PostCore(request.SiteId, request.WarehouseId,
            [new OpeningStockLineRequest { MaterialId = request.MaterialId, Quantity = request.Quantity, UnitCost = request.UnitCost }],
            request.RequestId, cancellationToken);
        if (error is not null) return error;
        var result = Map(rows![0]);
        return replay ? Ok(result) : CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("vouchers")]
    public async Task<ActionResult<OpeningStockVoucherResponse>> CreateVoucher(OpeningStockVoucherRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty) return BadRequest("Request ID is required.");
        var (error, rows, replay) = await PostCore(request.SiteId, request.WarehouseId, request.Lines, request.RequestId, cancellationToken);
        if (error is not null) return error;
        var voucher = Voucher(rows!);
        return replay ? Ok(voucher) : CreatedAtAction(nameof(GetVoucher), new { id = voucher.Id }, voucher);
    }

    private async Task<(ActionResult? Error, List<OpeningStockEntry>? Rows, bool Replay)> PostCore(
        int? siteId, int? warehouseId, List<OpeningStockLineRequest> lines, Guid? requestId, CancellationToken cancellationToken)
    {
        if (siteId.HasValue == warehouseId.HasValue || siteId is <= 0 || warehouseId is <= 0)
            return (BadRequest("Select exactly one site or warehouse."), null, false);
        if (lines is null || lines.Count is < 1 or > 100 || lines.Any(x => x is null || x.MaterialId <= 0 ||
            x.Quantity is < 0.001m or > 1000000m || x.UnitCost is < 0m or > 1000000m ||
            decimal.Round(x.Quantity, 3) != x.Quantity || decimal.Round(x.UnitCost, 2) != x.UnitCost) ||
            lines.Select(x => x.MaterialId).Distinct().Count() != lines.Count)
            return (BadRequest("Enter 1–100 distinct materials with valid quantity and unit cost."), null, false);
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return (Unauthorized(), null, false);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (requestId.HasValue)
                await stock.LockAsync($"SROpeningRequest:{requestId}", cancellationToken);
        // Acquire stock locks before serializable request reads to avoid lock inversion.
        var materialIds = lines.Select(x => x.MaterialId).OrderBy(x => x).ToArray();
        foreach (var id in materialIds)
            await stock.LockLocationAsync(siteId, warehouseId, id, cancellationToken);
        if (requestId.HasValue)
        {
            var existing = await db.OpeningStockEntries.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == requestId, cancellationToken);
            if (existing is not null)
            {
                var previous = await ReadVoucher(existing.Id, cancellationToken);
                if (existing.PostedByUserId != userId || existing.SiteId != siteId || existing.WarehouseId != warehouseId ||
                    previous.Count != lines.Count || lines.Any(line => !previous.Any(x =>
                        x.MaterialId == line.MaterialId && x.Quantity == line.Quantity && x.UnitCost == line.UnitCost)))
                    return (Conflict("Opening request already belongs to a different voucher."), null, false);
                await transaction.CommitAsync(cancellationToken);
                return (null, previous, true);
            }
        }
        if (siteId is int sid)
        {
            var site = await db.Sites.AsNoTracking().Include(x => x.Project).FirstOrDefaultAsync(x => x.Id == sid, cancellationToken);
            if (site is null) return (BadRequest("Site does not exist."), null, false);
            if (!site.IsActive || !site.Project.IsActive) return (Conflict("Site and project must be active."), null, false);
        }
        else
        {
            var warehouse = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(x => x.Id == warehouseId, cancellationToken);
            if (warehouse is null) return (BadRequest("Warehouse does not exist."), null, false);
            if (!warehouse.IsActive) return (Conflict("Warehouse must be active."), null, false);
        }
        var materials = await db.Materials.AsNoTracking().Where(x => materialIds.Contains(x.Id)).ToListAsync(cancellationToken);
        if (materials.Count != materialIds.Length) return (BadRequest("Material does not exist."), null, false);
        if (materials.Any(x => !x.IsActive)) return (Conflict("Material must be active."), null, false);
        if (await db.OpeningStockEntries.AnyAsync(x => x.SiteId == siteId && x.WarehouseId == warehouseId &&
                materialIds.Contains(x.MaterialId), cancellationToken))
            return (Conflict("Opening stock already posted for this location and material."), null, false);
        if (await db.PurchaseInvoiceLines.AnyAsync(x => x.PurchaseInvoice.SiteId == siteId &&
                x.PurchaseInvoice.WarehouseId == warehouseId && materialIds.Contains(x.MaterialId) &&
                x.PurchaseInvoice.Receipt != null, cancellationToken) ||
            await db.StockMovements.AnyAsync(x => x.SiteId == siteId && x.WarehouseId == warehouseId &&
                materialIds.Contains(x.MaterialId), cancellationToken))
            return (Conflict("Opening stock cannot be posted after site stock movements."), null, false);
        if (await db.MaterialTransfers.AnyAsync(x => materialIds.Contains(x.MaterialId) &&
            ((x.FromSiteId == siteId && x.FromWarehouseId == warehouseId) ||
             (x.ToSiteId == siteId && x.ToWarehouseId == warehouseId)), cancellationToken))
            return (Conflict("Opening stock cannot be posted after a material transfer."), null, false);

        var now = DateTime.UtcNow;
        var entries = lines.Select(x => new OpeningStockEntry { SiteId = siteId, WarehouseId = warehouseId,
            MaterialId = x.MaterialId, Quantity = x.Quantity, UnitCost = x.UnitCost, PostedByUserId = userId, PostedUtc = now }).ToList();
        entries[0].RequestId = requestId;
        try
        {
            db.OpeningStockEntries.Add(entries[0]);
            await db.SaveChangesAsync(cancellationToken);
            foreach (var entry in entries.Skip(1))
            {
                entry.VoucherId = entries[0].Id;
                db.OpeningStockEntries.Add(entry);
            }
            await db.SaveChangesAsync(cancellationToken);
            var result = await ReadVoucher(entries[0].Id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (null, result, false);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return (Conflict("Opening stock already posted for this location and material."), null, false);
        }
    }

    private static IQueryable<OpeningStockEntry> Details(IQueryable<OpeningStockEntry> query) =>
        query.Include(x => x.Site).ThenInclude(x => x!.Project).Include(x => x.Warehouse).Include(x => x.Material);
    private Task<List<OpeningStockEntry>> ReadVoucher(int id, CancellationToken cancellationToken) =>
        Details(db.OpeningStockEntries.AsNoTracking().Where(x => x.Id == id || x.VoucherId == id))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
    private static OpeningStockVoucherResponse Voucher(List<OpeningStockEntry> rows) =>
        new(rows[0].Id, rows.Select(Map).ToList());

    private static OpeningStockResponse Map(OpeningStockEntry entry) =>
        new(entry.Id, entry.SiteId, entry.Site?.Name, entry.Site?.ProjectId,
            entry.Site?.Project.Name, entry.MaterialId, entry.Material.Name,
            entry.Material.Unit, entry.Quantity, entry.UnitCost,
            decimal.Round(entry.Quantity * entry.UnitCost, 2, MidpointRounding.AwayFromZero), entry.PostedUtc, entry.WarehouseId, entry.Warehouse?.Name);
}
