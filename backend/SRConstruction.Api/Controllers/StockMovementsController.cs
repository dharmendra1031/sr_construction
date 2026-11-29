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
            .Select(x => x.IssueCost).ToListAsync(cancellationToken);
        return Ok(new SiteIssueCostSummary(values.Sum(x => x ?? 0),
            values.Count(x => x.HasValue), values.Count(x => !x.HasValue)));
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

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("site-material-issues")]
    public async Task<ActionResult<SiteMaterialIssueResponse>> PostIssue(
        SiteMaterialIssueRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.WorkFront) ||
            string.IsNullOrWhiteSpace(request.IssuedTo) || decimal.Round(request.Quantity, 3) != request.Quantity)
            return BadRequest("Work front, recipient and up to three quantity decimals are required.");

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
        if (request.Quantity > available)
            return Conflict("Insufficient site stock.");
        if (balance.Value < 0) return Conflict("Invalid inventory valuation.");

        var movement = NewMovement(request.SiteId, request.MaterialId,
            StockMovementKind.SiteIssue, available, -request.Quantity, userId.Value);
        movement.IssueCost = balance.CostOf(request.Quantity);
        movement.WorkFront = request.WorkFront.Trim();
        movement.IssuedTo = request.IssuedTo.Trim();

        db.StockMovements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        movement.Site = site;
        movement.Material = material;
        return CreatedAtAction(nameof(GetIssue),
            new { id = movement.Id }, MapIssue(movement));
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
        page > 0 && pageSize is >= 1 and <= 100 &&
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
