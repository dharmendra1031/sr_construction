using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/sites")]
public sealed class SitesController(ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SiteResponse>>> List(
        [FromQuery] int? projectId, [FromQuery] string? search,
        [FromQuery] bool? active, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Page must be positive and pageSize must be between 1 and 100.");

        var query = db.Sites.AsNoTracking();
        if (projectId.HasValue)
            query = query.Where(x => x.ProjectId == projectId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) ||
                                     x.Name.Contains(term) ||
                                     x.Location.Contains(term));
        }

        if (active.HasValue)
            query = query.Where(x => x.IsActive == active.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new SiteResponse(x.Id, x.ProjectId, x.Project.Name,
                x.Code, x.Name, x.Location, x.SupervisorName, x.WorkStage, x.IsActive))
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<SiteResponse>(items, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SiteResponse>> Get(int id, CancellationToken cancellationToken)
    {
        var site = await db.Sites.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new SiteResponse(x.Id, x.ProjectId, x.Project.Name,
                x.Code, x.Name, x.Location, x.SupervisorName, x.WorkStage, x.IsActive))
            .FirstOrDefaultAsync(cancellationToken);

        return site is null ? NotFound() : Ok(site);
    }

    [Authorize(Roles = UserRoles.ProjectEditors)]
[HttpPost]
    public async Task<ActionResult<SiteResponse>> Create(
        SiteRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateText(request))
            return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync("SRMasterSite", cancellationToken);
        var project = await db.Projects.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.ProjectId, cancellationToken);

        if (project is null)
            return BadRequest("Project does not exist.");
        if (!project.IsActive)
            return Conflict("Cannot add a site to an inactive project.");

        if (string.IsNullOrWhiteSpace(request.Code))
            request.Code = await MasterCodes.NextAsync(db.Sites.Where(x => x.ProjectId == request.ProjectId).Select(x => x.Code), cancellationToken);
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Sites.AnyAsync(x => x.ProjectId == request.ProjectId && x.Code == code, cancellationToken))
            return Conflict("Site code already exists for this project.");

        var normalizedName = request.Name.Trim().ToUpperInvariant();
        if (await db.Sites.AnyAsync(x => x.ProjectId == request.ProjectId && x.Name.Trim().ToUpper() == normalizedName, cancellationToken))
            return Conflict("Site name already exists in this project. Select or rename the existing site.");

        var site = new Site();
        Apply(site, request);
        db.Sites.Add(site);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            return Conflict("Site code already exists for this project.");
        }

        await transaction.CommitAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = site.Id }, Map(site, project.Name));
    }

    [Authorize(Roles = UserRoles.ProjectEditors)]
[HttpPut("{id:int}")]
    public async Task<ActionResult<SiteResponse>> Update(
        int id, SiteRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateText(request))
            return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync("SRMasterSite", cancellationToken);
        var site = await db.Sites.FindAsync([id], cancellationToken);
        if (site is null)
            return NotFound();
        if (await db.Projects.AnyAsync(x => x.Id == site.ProjectId && x.FinanciallyClosedUtc != null, cancellationToken))
            return Conflict("Project is financially closed.");

        var project = await db.Projects.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.ProjectId, cancellationToken);

        if (project is null)
            return BadRequest("Project does not exist.");
        if (!project.IsActive)
            return Conflict("Cannot assign a site to an inactive project.");

        if (string.IsNullOrWhiteSpace(request.Code)) request.Code = site.Code;
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Sites.AnyAsync(
            x => x.Id != id && x.ProjectId == request.ProjectId && x.Code == code,
            cancellationToken))
            return Conflict("Site code already exists for this project.");

        var normalizedName = request.Name.Trim().ToUpperInvariant();
        if (await db.Sites.AnyAsync(x => x.Id != id && x.ProjectId == request.ProjectId && x.Name.Trim().ToUpper() == normalizedName, cancellationToken))
            return Conflict("Site name already exists in this project. Select or rename the existing site.");

        if (site.ProjectId != request.ProjectId &&
            (await db.OpeningStockEntries.AnyAsync(
                x => x.SiteId == id, cancellationToken) ||
             await db.PurchaseInvoices.AnyAsync(
                x => x.SiteId == id && x.CancelledUtc == null, cancellationToken) ||
             await db.StockMovements.AnyAsync(x => x.SiteId == id, cancellationToken) ||
             await db.MaterialTransfers.AnyAsync(x => x.FromSiteId == id || x.ToSiteId == id, cancellationToken)))
            return Conflict("Cannot change project after site purchase or stock activity.");

        Apply(site, request);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            return Conflict("Site code already exists for this project.");
        }

        await transaction.CommitAsync(cancellationToken);
        return Ok(Map(site, project.Name));
    }

    [Authorize(Roles = UserRoles.ProjectEditors)]
[HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(
        int id, StatusRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var site = await db.Sites.FindAsync([id], cancellationToken);
        if (site is null)
            return NotFound();

        if (!request.IsActive && site.IsActive &&
            await stock.HasOutstandingStockAsync(id, cancellationToken))
            return Conflict("Site has remaining material stock or pending transfers. Resolve them before deactivating the site.");

        if (!request.IsActive && site.IsActive &&
            await db.PurchaseInvoices.AnyAsync(x => x.SiteId == id && x.Receipt == null && x.CancelledUtc == null, cancellationToken))
            return Conflict("Receive pending purchase invoices before deactivating the site.");

        if (request.IsActive && !await db.Projects
                .AnyAsync(x => x.Id == site.ProjectId && x.IsActive, cancellationToken))
            return Conflict("Inactive projects cannot have active sites.");

        site.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private bool ValidateText(SiteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            ModelState.AddModelError(nameof(request.Name), "Site name is required.");
        return ModelState.IsValid;
    }

    private static void Apply(Site site, SiteRequest request)
    {
        site.ProjectId = request.ProjectId;
        site.Code = request.Code.Trim().ToUpperInvariant();
        site.Name = request.Name.Trim();
        site.Location = request.Location?.Trim() ?? "";
        site.SupervisorName = request.SupervisorName?.Trim() ?? "";
        site.WorkStage = request.WorkStage?.Trim() ?? "";
    }

    private static SiteResponse Map(Site site, string projectName) =>
        new(site.Id, site.ProjectId, projectName, site.Code,
            site.Name, site.Location, site.SupervisorName,
            site.WorkStage, site.IsActive);

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
