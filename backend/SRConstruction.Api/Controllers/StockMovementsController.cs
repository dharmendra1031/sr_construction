using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class StockMovementsController(
    ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet("stock-adjustments")]
    public async Task<ActionResult<PagedResult<StockAdjustmentResponse>>> ListAdjustments(
        [FromQuery] int? projectId, [FromQuery] int? siteId, [FromQuery] int? warehouseId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (!ValidAdjustmentFilter(projectId, siteId, warehouseId, page, pageSize))
            return BadRequest("Invalid filter or pagination.");
        var query = FilterAdjustments(projectId, siteId, warehouseId);
        var total = await query.CountAsync(cancellationToken);
        var items = await IncludeDetails(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return Ok(new PagedResult<StockAdjustmentResponse>(items.Select(MapAdjustment).ToList(), total, page, pageSize));
    }

    [HttpGet("stock-adjustments/vouchers")]
    public async Task<ActionResult<PagedResult<StockAdjustmentVoucherResponse>>> ListAdjustmentVouchers(
        [FromQuery] int? projectId, [FromQuery] int? siteId, [FromQuery] int? warehouseId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (!ValidAdjustmentFilter(projectId, siteId, warehouseId, page, pageSize))
            return BadRequest("Invalid filter or pagination.");
        var roots = FilterAdjustments(projectId, siteId, warehouseId).Where(x => x.AdjustmentVoucherId == null);
        var total = await roots.CountAsync(cancellationToken);
        var ids = await roots.OrderByDescending(x => x.Id).Skip((page - 1) * pageSize)
            .Take(pageSize).Select(x => x.Id).ToListAsync(cancellationToken);
        var rows = await IncludeDetails(db.StockMovements.AsNoTracking()).Where(x => x.Kind == StockMovementKind.Adjustment &&
            (ids.Contains(x.Id) || (x.AdjustmentVoucherId.HasValue && ids.Contains(x.AdjustmentVoucherId.Value))))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var groups = rows.ToLookup(x => x.AdjustmentVoucherId ?? x.Id);
        return Ok(new PagedResult<StockAdjustmentVoucherResponse>(
            ids.Select(id => MapAdjustmentVoucher(groups[id].ToList())).ToList(), total, page, pageSize));
    }

    [HttpGet("stock-adjustments/{id:int}")]
    public async Task<ActionResult<StockAdjustmentResponse>> GetAdjustment(int id, CancellationToken cancellationToken)
    {
        var entry = await IncludeDetails(db.StockMovements.AsNoTracking()).FirstOrDefaultAsync(x =>
            x.Id == id && x.Kind == StockMovementKind.Adjustment, cancellationToken);
        return entry is null ? NotFound() : Ok(MapAdjustment(entry));
    }

    [HttpGet("stock-adjustments/vouchers/{id:int}")]
    public async Task<ActionResult<StockAdjustmentVoucherResponse>> GetAdjustmentVoucher(int id, CancellationToken cancellationToken)
    {
        var rows = await ReadAdjustmentVoucher(id, cancellationToken);
        return rows.Count == 0 || rows[0].Id != id || rows[0].AdjustmentVoucherId != null
            ? NotFound() : Ok(MapAdjustmentVoucher(rows));
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("stock-adjustments")]
    public async Task<ActionResult<StockAdjustmentResponse>> PostAdjustment(StockAdjustmentRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty) return BadRequest("Request ID must not be empty.");
        if (request.RequestId.HasValue && !request.BookQuantity.HasValue)
            return BadRequest("Book quantity is required for retry-safe adjustments.");
        var (error, rows, replay) = await PostAdjustmentCore(request.SiteId, null, request.Reason,
            [new StockAdjustmentLineRequest { MaterialId = request.MaterialId, PhysicalQuantity = request.PhysicalQuantity,
                BookQuantity = request.BookQuantity ?? 0m }],
            request.RequestId, cancellationToken);
        if (error is not null) return error;
        var result = MapAdjustment(rows![0]);
        return replay ? Ok(result) : CreatedAtAction(nameof(GetAdjustment), new { id = result.Id }, result);
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("stock-adjustments/vouchers")]
    public async Task<ActionResult<StockAdjustmentVoucherResponse>> PostAdjustmentVoucher(
        StockAdjustmentVoucherRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty) return BadRequest("Request ID is required.");
        var (error, rows, replay) = await PostAdjustmentCore(request.SiteId, request.WarehouseId, request.Reason,
            request.Lines, request.RequestId, cancellationToken);
        if (error is not null) return error;
        var voucher = MapAdjustmentVoucher(rows!);
        return replay ? Ok(voucher) : CreatedAtAction(nameof(GetAdjustmentVoucher), new { id = voucher.Id }, voucher);
    }

    private async Task<(ActionResult? Error, List<StockMovement>? Rows, bool Replay)> PostAdjustmentCore(
        int? siteId, int? warehouseId, string reason, List<StockAdjustmentLineRequest> lines, Guid? requestId,
        CancellationToken cancellationToken)
    {
        if (siteId.HasValue == warehouseId.HasValue || siteId is <= 0 || warehouseId is <= 0 ||
            string.IsNullOrWhiteSpace(reason) || reason.Length > 200 || lines is null || lines.Count is < 1 or > 50 ||
            lines.Any(x => x is null || x.MaterialId <= 0 || x.PhysicalQuantity is < 0 or > 1000000 ||
                decimal.Round(x.PhysicalQuantity, 3) != x.PhysicalQuantity ||
                (requestId.HasValue && (x.BookQuantity < 0 || decimal.Round(x.BookQuantity, 3) != x.BookQuantity))) ||
            lines.Select(x => x.MaterialId).Distinct().Count() != lines.Count)
            return (BadRequest("Select one location, a reason and 1–50 distinct materials with valid counted quantities."), null, false);
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return (Unauthorized(), null, false);
        reason = reason.Trim();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (requestId.HasValue)
            await stock.LockAsync($"SRAdjustmentRequest:{requestId}", cancellationToken);
        // Acquire stock locks before serializable request reads to avoid lock inversion.
        var materialIds = lines.Select(x => x.MaterialId).OrderBy(x => x).ToArray();
        foreach (var id in materialIds) await stock.LockLocationAsync(siteId, warehouseId, id, cancellationToken);
        if (requestId.HasValue)
        {
            var existing = await db.StockMovements.AsNoTracking().SingleOrDefaultAsync(x => x.AdjustmentRequestId == requestId, cancellationToken);
            if (existing is not null)
            {
                var previous = await ReadAdjustmentVoucher(existing.Id, cancellationToken);
                if (existing.PostedByUserId != userId || existing.SiteId != siteId || existing.WarehouseId != warehouseId ||
                    existing.Reason != reason || previous.Count != lines.Count || lines.Any(line => !previous.Any(x =>
                        x.MaterialId == line.MaterialId && x.BookQuantity == line.BookQuantity &&
                        x.BookQuantity + x.QuantityChange == line.PhysicalQuantity)))
                    return (Conflict("Adjustment request already belongs to a different voucher."), null, false);
                await transaction.CommitAsync(cancellationToken);
                return (null, previous, true);
            }
        }
        if (siteId is int sid)
        {
            var site = await db.Sites.AsNoTracking().Include(x => x.Project).FirstOrDefaultAsync(x => x.Id == sid, cancellationToken);
            if (site is null || !site.IsActive || !site.Project.IsActive)
                return (Conflict("Project and site must be active."), null, false);
        }
        else if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            return (Conflict("Warehouse must be active."), null, false);
        if (await db.Materials.CountAsync(x => materialIds.Contains(x.Id) && x.IsActive, cancellationToken) != materialIds.Length)
            return (Conflict("All materials must exist and be active."), null, false);
        var balances = await stock.ReadBalancesAsync(siteId is int s ? [s] : [], materialIds, cancellationToken, warehouseId is int w ? [w] : []);
        var rows = new List<StockMovement>();
        var now = DateTime.UtcNow;
        foreach (var line in lines)
        {
            if (!balances.TryGetValue((siteId, warehouseId, line.MaterialId), out var balance) || balance.SourceId is null)
                return (Conflict($"No stock record for material {line.MaterialId} at this location."), null, false);
            if (requestId.HasValue && balance.Quantity != line.BookQuantity)
                return (Conflict("Book stock changed. Refresh the count before posting."), null, false);
            var difference = line.PhysicalQuantity - balance.Quantity;
            if (difference == 0) return (Conflict("Physical quantity equals book quantity; remove unchanged materials."), null, false);
            rows.Add(new StockMovement { SiteId = siteId, WarehouseId = warehouseId, MaterialId = line.MaterialId,
                Kind = StockMovementKind.Adjustment, BookQuantity = balance.Quantity, QuantityChange = difference,
                Reason = reason, PostedByUserId = userId.Value, PostedUtc = now });
        }
        rows[0].AdjustmentRequestId = requestId;
        db.StockMovements.Add(rows[0]);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var row in rows.Skip(1)) { row.AdjustmentVoucherId = rows[0].Id; db.StockMovements.Add(row); }
        await db.SaveChangesAsync(cancellationToken);
        var result = await ReadAdjustmentVoucher(rows[0].Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (null, result, false);
    }

    private IQueryable<StockMovement> FilterAdjustments(int? projectId, int? siteId, int? warehouseId)
    {
        var query = FilterMovements(StockMovementKind.Adjustment, projectId, siteId);
        return warehouseId.HasValue ? query.Where(x => x.WarehouseId == warehouseId) : query;
    }

    private static bool ValidAdjustmentFilter(int? projectId, int? siteId, int? warehouseId, int page, int pageSize) =>
        ValidPaging(projectId, siteId, page, pageSize) && warehouseId is not <= 0 &&
        !(warehouseId.HasValue && (siteId.HasValue || projectId.HasValue));

    private Task<List<StockMovement>> ReadAdjustmentVoucher(int id, CancellationToken cancellationToken) =>
        IncludeDetails(db.StockMovements.AsNoTracking()).Where(x => x.Kind == StockMovementKind.Adjustment &&
            (x.Id == id || x.AdjustmentVoucherId == id)).OrderBy(x => x.Id).ToListAsync(cancellationToken);

    private static StockAdjustmentVoucherResponse MapAdjustmentVoucher(List<StockMovement> rows) =>
        new(rows[0].Id, rows.Select(MapAdjustment).ToList());

    [HttpGet("site-material-issues")]
    public async Task<ActionResult<PagedResult<SiteMaterialIssueResponse>>> ListIssues(
        [FromQuery] int? projectId, [FromQuery] int? siteId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!ValidPaging(projectId, siteId, page, pageSize))
            return BadRequest("Invalid filter or pagination.");

        var query = FilterMovements(StockMovementKind.SiteIssue, projectId, siteId);
        var total = await query.CountAsync(cancellationToken);
        var items = await IncludeDetails(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<SiteMaterialIssueResponse>(
            items.Select(MapIssue).ToList(), total, page, pageSize));
    }

    [HttpGet("site-material-issues/summary")]
    public async Task<ActionResult<SiteIssueCostSummary>> IssueCostSummary(
        [FromQuery] int? projectId, [FromQuery] int? siteId, CancellationToken cancellationToken)
    {
        if (projectId is <= 0 || siteId is <= 0) return BadRequest("Invalid filter.");
        var values = await FilterMovements(StockMovementKind.SiteIssue, projectId, siteId)
            .Select(x => new { VoucherId = x.IssueVoucherId ?? x.Id, x.IssueCost }).ToListAsync(cancellationToken);
        var vouchers = values.GroupBy(x => x.VoucherId).ToList();
        var complete = vouchers.Count(x => x.All(y => y.IssueCost.HasValue));
        return Ok(new SiteIssueCostSummary(values.Sum(x => x.IssueCost ?? 0),
            values.Count(x => x.IssueCost.HasValue), values.Count(x => !x.IssueCost.HasValue),
            vouchers.Count, complete, vouchers.Count - complete));
    }

    [HttpGet("site-material-issues/{id:int}")]
    public async Task<ActionResult<SiteMaterialIssueResponse>> GetIssue(
        int id, CancellationToken cancellationToken)
    {
        var entry = await IncludeDetails(db.StockMovements.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id &&
                x.Kind == StockMovementKind.SiteIssue, cancellationToken);
        return entry is null ? NotFound() : Ok(MapIssue(entry));
    }

    [HttpGet("site-material-issues/vouchers")]
    public async Task<ActionResult<PagedResult<SiteMaterialIssueVoucherResponse>>> ListIssueVouchers(
        [FromQuery] int? projectId, [FromQuery] int? siteId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (!ValidPaging(projectId, siteId, page, pageSize))
            return BadRequest("Invalid filter or pagination.");
        var roots = FilterMovements(StockMovementKind.SiteIssue, projectId, siteId)
            .Where(x => x.IssueVoucherId == null);
        var total = await roots.CountAsync(cancellationToken);
        var ids = await roots.OrderByDescending(x => x.Id).Skip((page - 1) * pageSize)
            .Take(pageSize).Select(x => x.Id).ToListAsync(cancellationToken);
        var rows = await IncludeDetails(db.StockMovements.AsNoTracking())
            .Where(x => x.Kind == StockMovementKind.SiteIssue &&
                (ids.Contains(x.Id) || (x.IssueVoucherId.HasValue && ids.Contains(x.IssueVoucherId.Value))))
            .ToListAsync(cancellationToken);
        var groups = rows.ToLookup(x => x.IssueVoucherId ?? x.Id);
        return Ok(new PagedResult<SiteMaterialIssueVoucherResponse>(
            ids.Select(id => MapVoucher(groups[id].OrderBy(x => x.Id).ToList())).ToList(), total, page, pageSize));
    }

    [HttpGet("site-material-issues/vouchers/{id:int}")]
    public async Task<ActionResult<SiteMaterialIssueVoucherResponse>> GetIssueVoucher(int id, CancellationToken cancellationToken)
    {
        var rows = await ReadVoucher(id, cancellationToken);
        return rows.Count == 0 || rows[0].Id != id || rows[0].IssueVoucherId != null
            ? NotFound() : Ok(MapVoucher(rows));
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("site-material-issues")]
    public async Task<ActionResult<SiteMaterialIssueResponse>> PostIssue(
        SiteMaterialIssueRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty) return BadRequest("Request ID must not be empty.");
        var (error, rows, replay) = await PostIssueCore(request.SiteId, request.WorkFront, request.IssuedTo,
            [new SiteMaterialIssueLineRequest { MaterialId = request.MaterialId, Quantity = request.Quantity }],
            request.RequestId, cancellationToken);
        if (error is not null) return error;
        var result = MapIssue(rows![0]);
        return replay ? Ok(result) : CreatedAtAction(nameof(GetIssue), new { id = result.Id }, result);
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("site-material-issues/vouchers")]
    public async Task<ActionResult<SiteMaterialIssueVoucherResponse>> PostIssueVoucher(
        SiteMaterialIssueVoucherRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty)
            return BadRequest("Request ID is required.");
        var (error, rows, replay) = await PostIssueCore(request.SiteId, request.WorkFront, request.IssuedTo,
            request.Lines, request.RequestId, cancellationToken);
        if (error is not null) return error;
        var voucher = MapVoucher(rows!);
        return replay ? Ok(voucher) : CreatedAtAction(nameof(GetIssueVoucher), new { id = voucher.Id }, voucher);
    }

    private async Task<(ActionResult? Error, List<StockMovement>? Rows, bool Replay)> PostIssueCore(
        int siteId, string workFront, string issuedTo, List<SiteMaterialIssueLineRequest> lines,
        Guid? requestId, CancellationToken cancellationToken)
    {
        if (siteId <= 0 || string.IsNullOrWhiteSpace(workFront) || workFront.Length > 150 ||
            string.IsNullOrWhiteSpace(issuedTo) || issuedTo.Length > 120 || lines is null ||
            lines.Count is < 1 or > 50 || lines.Any(x => x is null || x.MaterialId <= 0 ||
                x.Quantity is < 0.001m or > 1000000m || decimal.Round(x.Quantity, 3) != x.Quantity) ||
            lines.Select(x => x.MaterialId).Distinct().Count() != lines.Count)
            return (BadRequest("Select a site, work front, recipient and 1–50 unique materials with valid quantities."), null, false);

        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return (Unauthorized(), null, false);
        workFront = workFront.Trim();
        issuedTo = issuedTo.Trim();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (requestId.HasValue)
            await stock.LockAsync($"SRIssueRequest:{requestId}", cancellationToken);

        // Acquire material locks before SERIALIZABLE request lookups, whose
        // key-range locks can otherwise block another voucher's insert.
        foreach (var line in lines.OrderBy(x => x.MaterialId))
            await stock.LockStockAsync(siteId, line.MaterialId, cancellationToken);

        if (requestId.HasValue)
        {
            var existing = await db.StockMovements.AsNoTracking().SingleOrDefaultAsync(
                x => x.IssueRequestId == requestId, cancellationToken);
            if (existing is not null)
            {
                var previous = await ReadVoucher(existing.Id, cancellationToken);
                if (existing.PostedByUserId != userId || existing.SiteId != siteId ||
                    existing.WorkFront != workFront || existing.IssuedTo != issuedTo ||
                    previous.Count != lines.Count || lines.Any(line => !previous.Any(
                        x => x.MaterialId == line.MaterialId && x.QuantityChange == -line.Quantity)))
                    return (Conflict("Issue request already belongs to a different voucher."), null, false);
                await transaction.CommitAsync(cancellationToken);
                return (null, previous, true);
            }
        }

        // All material locks are already held. Load the location, material masters
        // and six stock event sources once for the complete voucher.
        var materialIds = lines.Select(x => x.MaterialId).ToArray();
        var site = await db.Sites.AsNoTracking().Include(x => x.Project)
            .FirstOrDefaultAsync(x => x.Id == siteId, cancellationToken);
        var materials = await db.Materials.AsNoTracking().Where(x => materialIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var balances = await stock.ReadBalancesAsync([siteId], materialIds, cancellationToken);
        var rows = new List<StockMovement>();
        var postedUtc = DateTime.UtcNow;
        foreach (var line in lines)
        {
            if (site is null || !materials.TryGetValue(line.MaterialId, out var material) ||
                !balances.TryGetValue((siteId, null, line.MaterialId), out var balance) || balance.SourceId is null)
                return (Conflict($"No stock record for material {line.MaterialId} at this site."), null, false);
            if (!Active(site, material))
                return (Conflict("Project, site and material must be active."), null, false);
            if (line.Quantity > balance.Quantity)
                return (Conflict($"Insufficient site stock for {material.Name}."), null, false);
            if (balance.Value < 0) return (Conflict("Invalid inventory valuation."), null, false);
            var row = NewMovement(siteId, line.MaterialId, StockMovementKind.SiteIssue,
                balance.Quantity, -line.Quantity, userId.Value);
            row.IssueCost = balance.CostOf(line.Quantity);
            row.WorkFront = workFront;
            row.IssuedTo = issuedTo;
            row.PostedUtc = postedUtc;
            rows.Add(row);
        }

        // The first existing numeric stock-movement ID is the voucher number.
        // Legacy single issues remain unchanged; no parallel inventory ledger.
        rows[0].IssueRequestId = requestId;
        db.StockMovements.Add(rows[0]);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var row in rows.Skip(1))
        {
            row.IssueVoucherId = rows[0].Id;
            db.StockMovements.Add(row);
        }
        await db.SaveChangesAsync(cancellationToken);
        var result = await ReadVoucher(rows[0].Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (null, result, false);
    }

    private Task<List<StockMovement>> ReadVoucher(int id, CancellationToken cancellationToken) =>
        IncludeDetails(db.StockMovements.AsNoTracking()).Where(x => x.Kind == StockMovementKind.SiteIssue &&
            (x.Id == id || x.IssueVoucherId == id)).OrderBy(x => x.Id).ToListAsync(cancellationToken);

    private static SiteMaterialIssueVoucherResponse MapVoucher(List<StockMovement> rows)
    {
        var root = rows[0];
        return new(root.Id, root.SiteId!.Value, root.Site!.ProjectId, root.Site.Project.Name, root.Site.Name,
            root.WorkFront, root.IssuedTo, root.PostedUtc, rows.Select(MapIssue).ToList(),
            rows.All(x => x.IssueCost.HasValue) ? rows.Sum(x => x.IssueCost) : null);
    }

    private IQueryable<StockMovement> FilterMovements(
        StockMovementKind kind, int? projectId, int? siteId)
    {
        var query = db.StockMovements.AsNoTracking().Where(x => x.Kind == kind);
        if (projectId.HasValue)
            query = query.Where(x => x.Site != null && x.Site.ProjectId == projectId.Value);
        if (siteId.HasValue)
            query = query.Where(x => x.SiteId == siteId.Value);
        return query;
    }

    private static IQueryable<StockMovement> IncludeDetails(
        IQueryable<StockMovement> query) =>
        query.Include(x => x.Site).ThenInclude(x => x!.Project)
            .Include(x => x.Warehouse).Include(x => x.Material);

    private static bool ValidPaging(int? projectId, int? siteId, int page, int pageSize) =>
        page > 0 && pageSize is >= 1 and <= 100 && (long)(page - 1) * pageSize <= int.MaxValue &&
        projectId is not <= 0 && siteId is not <= 0;

    private static bool Active(Site site, Material material) =>
        site.IsActive && site.Project.IsActive && material.IsActive;

    private static StockMovement NewMovement(int siteId, int materialId,
        StockMovementKind kind, decimal bookQuantity, decimal change, int userId) =>
        new()
        {
            SiteId = siteId,
            MaterialId = materialId,
            Kind = kind,
            BookQuantity = bookQuantity,
            QuantityChange = change,
            PostedByUserId = userId,
            PostedUtc = DateTime.UtcNow
        };

    private static StockAdjustmentResponse MapAdjustment(StockMovement item) =>
        new(item.Id, item.SiteId, item.Site?.ProjectId, item.Site?.Project.Name,
            item.Site?.Name, item.MaterialId, item.Material.Name, item.Material.Unit,
            item.BookQuantity, item.BookQuantity + item.QuantityChange,
            item.QuantityChange, item.Reason, item.PostedUtc, item.WarehouseId, item.Warehouse?.Name);

    private static SiteMaterialIssueResponse MapIssue(StockMovement item) =>
        new(item.Id, item.SiteId!.Value, item.Site!.ProjectId, item.Site.Project.Name,
            item.Site.Name, item.MaterialId, item.Material.Name, item.Material.Unit,
            -item.QuantityChange, item.BookQuantity + item.QuantityChange,
            item.WorkFront, item.IssuedTo, item.PostedUtc, item.IssueCost);
}
