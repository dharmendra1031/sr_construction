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
        [FromQuery] int? projectId, [FromQuery] int? siteId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!ValidPaging(projectId, siteId, page, pageSize))
            return BadRequest("Invalid filter or pagination.");

        var query = FilterMovements(StockMovementKind.Adjustment, projectId, siteId);
        var total = await query.CountAsync(cancellationToken);
        var items = await IncludeDetails(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<StockAdjustmentResponse>(
            items.Select(MapAdjustment).ToList(), total, page, pageSize));
    }

    [HttpGet("stock-adjustments/{id:int}")]
    public async Task<ActionResult<StockAdjustmentResponse>> GetAdjustment(
        int id, CancellationToken cancellationToken)
    {
        var entry = await IncludeDetails(db.StockMovements.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id &&
                x.Kind == StockMovementKind.Adjustment, cancellationToken);
        return entry is null ? NotFound() : Ok(MapAdjustment(entry));
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("stock-adjustments")]
    public async Task<ActionResult<StockAdjustmentResponse>> PostAdjustment(
        StockAdjustmentRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || decimal.Round(request.PhysicalQuantity, 3) != request.PhysicalQuantity)
            return BadRequest("Reason and up to three quantity decimals are required.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var position = await stock.ReadBalanceForUpdateAsync(
            request.SiteId, request.MaterialId, cancellationToken);
        if (position is null)
            return Conflict("No opening stock or posted receipt exists for this site and material.");

        var (site, material, balance) = position.Value;
        var available = balance.Quantity;
        if (!Active(site, material))
            return Conflict("Project, site and material must be active.");

        var difference = request.PhysicalQuantity - available;
        if (difference == 0)
            return Conflict("Physical quantity equals book quantity.");

        var movement = NewMovement(request.SiteId, request.MaterialId,
            StockMovementKind.Adjustment, available, difference, userId.Value);
        movement.Reason = request.Reason.Trim();

        db.StockMovements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        movement.Site = site;
        movement.Material = material;
        return CreatedAtAction(nameof(GetAdjustment),
            new { id = movement.Id }, MapAdjustment(movement));
    }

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
        var (error, rows, _) = await PostIssueCore(request.SiteId, request.WorkFront, request.IssuedTo,
            [new SiteMaterialIssueLineRequest { MaterialId = request.MaterialId, Quantity = request.Quantity }],
            null, cancellationToken);
        if (error is not null) return error;
        var row = rows![0];
        return CreatedAtAction(nameof(GetIssue), new { id = row.Id }, MapIssue(row));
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
        {
            await stock.LockAsync($"SRIssueRequest:{requestId}", cancellationToken);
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

        // Lock every material in a consistent order before reading any balance.
        foreach (var line in lines.OrderBy(x => x.MaterialId))
            await stock.LockStockAsync(siteId, line.MaterialId, cancellationToken);

        var rows = new List<StockMovement>();
        var postedUtc = DateTime.UtcNow;
        foreach (var line in lines)
        {
            var position = await stock.ReadBalanceForUpdateAsync(siteId, line.MaterialId, cancellationToken);
            if (position is null)
                return (Conflict($"No stock record for material {line.MaterialId} at this site."), null, false);
            var (site, material, balance) = position.Value;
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
        return new(root.Id, root.SiteId, root.Site.ProjectId, root.Site.Project.Name, root.Site.Name,
            root.WorkFront, root.IssuedTo, root.PostedUtc, rows.Select(MapIssue).ToList(),
            rows.All(x => x.IssueCost.HasValue) ? rows.Sum(x => x.IssueCost) : null);
    }

    private IQueryable<StockMovement> FilterMovements(
        StockMovementKind kind, int? projectId, int? siteId)
    {
        var query = db.StockMovements.AsNoTracking().Where(x => x.Kind == kind);
        if (projectId.HasValue)
            query = query.Where(x => x.Site.ProjectId == projectId.Value);
        if (siteId.HasValue)
            query = query.Where(x => x.SiteId == siteId.Value);
        return query;
    }

    private static IQueryable<StockMovement> IncludeDetails(
        IQueryable<StockMovement> query) =>
        query.Include(x => x.Site).ThenInclude(x => x.Project)
            .Include(x => x.Material);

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
        new(item.Id, item.SiteId, item.Site.ProjectId, item.Site.Project.Name,
            item.Site.Name, item.MaterialId, item.Material.Name, item.Material.Unit,
            item.BookQuantity, item.BookQuantity + item.QuantityChange,
            item.QuantityChange, item.Reason, item.PostedUtc);

    private static SiteMaterialIssueResponse MapIssue(StockMovement item) =>
        new(item.Id, item.SiteId, item.Site.ProjectId, item.Site.Project.Name,
            item.Site.Name, item.MaterialId, item.Material.Name, item.Material.Unit,
            -item.QuantityChange, item.BookQuantity + item.QuantityChange,
            item.WorkFront, item.IssuedTo, item.PostedUtc, item.IssueCost);
}
