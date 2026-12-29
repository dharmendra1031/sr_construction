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
[Route("api/projects")]
public sealed class ProjectsController(ConstructionDbContext db, StockPostingService stock, IHostEnvironment environment) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProjectResponse>>> List(
        [FromQuery] string? search, [FromQuery] bool? active, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue || status is not (null or "Active" or "Completed" or "Closed"))
            return BadRequest("Page must be positive and pageSize must be between 1 and 100.");

        var query = db.Projects.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) ||
                                     x.Name.Contains(term) ||
                                     x.Customer.Name.Contains(term));
        }

        if (active.HasValue)
            query = query.Where(x => x.IsActive == active.Value);
        if (status == "Active") query = query.Where(x => x.IsActive);
        if (status == "Completed") query = query.Where(x => !x.IsActive && x.FinanciallyClosedUtc == null);
        if (status == "Closed") query = query.Where(x => x.FinanciallyClosedUtc != null);

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ProjectResponse(x.Id, x.Code, x.Name, x.Customer.Name,
                x.Location, x.ManagerName, x.ContractValue, x.ProgressPercentage, x.IsActive, x.CustomerId, x.FinanciallyClosedUtc))
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<ProjectResponse>(items, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProjectResponse>> Get(int id, CancellationToken cancellationToken)
    {
        var project = await db.Projects.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new ProjectResponse(x.Id, x.Code, x.Name, x.Customer.Name,
                x.Location, x.ManagerName, x.ContractValue, x.ProgressPercentage, x.IsActive, x.CustomerId, x.FinanciallyClosedUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return project is null ? NotFound() : Ok(project);
    }

    [Authorize(Roles = UserRoles.ProjectEditors)]
[HttpPost]
    public async Task<ActionResult<ProjectResponse>> Create(
        ProjectRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateText(request))
            return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync("SRMasterProject", cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Code))
            request.Code = await MasterCodes.NextAsync(db.Projects.Select(x => x.Code), cancellationToken);
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Projects.AnyAsync(x => x.Code == code, cancellationToken))
            return Conflict("Project code already exists.");

        var customer = await db.Customers.FindAsync([request.CustomerId], cancellationToken);
        if (customer is null || !customer.IsActive)
            return Conflict("Select an existing active client.");

        var normalizedName = request.Name.Trim().ToUpperInvariant();
        if (await db.Projects.AnyAsync(x => x.CustomerId == request.CustomerId && x.Name.Trim().ToUpper() == normalizedName, cancellationToken))
            return Conflict("Project name already exists for this client.");

        var project = new Project();
        Apply(project, request, customer);
        db.Projects.Add(project);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            return Conflict("Project code already exists.");
        }

        await transaction.CommitAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = project.Id }, Map(project));
    }

    [Authorize(Roles = UserRoles.ProjectEditors)]
[HttpPut("{id:int}")]
    public async Task<ActionResult<ProjectResponse>> Update(
        int id, ProjectRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateText(request))
            return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync("SRMasterProject", cancellationToken);
        await stock.LockAsync($"SRProjectFinancial:{id}", cancellationToken);
        var project = await db.Projects.FindAsync([id], cancellationToken);
        if (project is null)
            return NotFound();

        if (!project.IsActive)
            return Conflict("Reopen the completed project before editing its master details.");

        if (string.IsNullOrWhiteSpace(request.Code)) request.Code = project.Code;
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Projects.AnyAsync(x => x.Id != id && x.Code == code, cancellationToken))
            return Conflict("Project code already exists.");

        var customer = await db.Customers.FindAsync([request.CustomerId], cancellationToken);
        if (customer is null || (!customer.IsActive && request.CustomerId != project.CustomerId))
            return Conflict("Select an existing active client.");
        var normalizedName = request.Name.Trim().ToUpperInvariant();
        if (await db.Projects.AnyAsync(x => x.Id != id && x.CustomerId == request.CustomerId && x.Name.Trim().ToUpper() == normalizedName, cancellationToken))
            return Conflict("Project name already exists for this client.");

        if (request.CustomerId != project.CustomerId &&
            (await db.RaBillIssues.AnyAsync(x => x.RaBill.ProjectId == id, cancellationToken) ||
             await db.CustomerCashEntries.AnyAsync(x => x.ProjectId == id, cancellationToken)))
            return Conflict("Client cannot be changed after project financial transactions.");

        Apply(project, request, customer);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            return Conflict("Project code already exists.");
        }

        await transaction.CommitAsync(cancellationToken);
        return Ok(Map(project));
    }

    [Authorize(Roles = UserRoles.ProjectEditors)]
[HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(
        int id, StatusRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync($"SRProjectFinancial:{id}", cancellationToken);
        var project = await db.Projects.FindAsync([id], cancellationToken);
        if (project is null)
            return NotFound();

        if (project.FinanciallyClosedUtc.HasValue)
            return Conflict("Financially closed project must be reopened through the financial reopening action.");

        if (!request.IsActive &&
            await db.Sites.AnyAsync(x => x.ProjectId == id && x.IsActive, cancellationToken))
            return Conflict("Close all construction sites before completing the project.");

        // IsActive controls site operations, not financial settlement.
        // Completed projects can still create and issue final RA bills.
        if (request.IsActive && !project.IsActive && !User.IsInRole(UserRoles.Admin))
            return Forbid();

        project.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpGet("{id:int}/closing-check")]
    public async Task<ActionResult<ProjectClosingCheckResponse>> ClosingCheck(
        int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var project = await db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (project is null) return NotFound();
        var result = await ProjectClosingCheck.ReadAsync(db, stock, project, cancellationToken, environment.IsEnvironment("Testing"));
        await transaction.CommitAsync(cancellationToken);
        return Ok(result);
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("{id:int}/financial-close")]
    public Task<IActionResult> FinancialClose(int id, ProjectFinancialTransitionRequest request,
        CancellationToken cancellationToken) => ChangeFinancialStatus(id, request, true, cancellationToken);

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("{id:int}/financial-reopen")]
    public Task<IActionResult> FinancialReopen(int id, ProjectFinancialTransitionRequest request,
        CancellationToken cancellationToken) => ChangeFinancialStatus(id, request, false, cancellationToken);

    [Authorize(Roles = UserRoles.Admin)]
    [HttpGet("{id:int}/financial-history")]
    public async Task<ActionResult<IReadOnlyList<ProjectFinancialEventResponse>>> FinancialHistory(
        int id, CancellationToken cancellationToken)
    {
        if (!await db.Projects.AnyAsync(x => x.Id == id, cancellationToken)) return NotFound();
        return Ok(await db.ProjectFinancialEvents.AsNoTracking().Where(x => x.ProjectId == id)
            .OrderByDescending(x => x.Id).Select(x => new ProjectFinancialEventResponse(
                x.Id, x.Action, x.Reason, x.PerformedByUserId, x.PerformedUtc)).ToListAsync(cancellationToken));
    }

    private async Task<IActionResult> ChangeFinancialStatus(int id, ProjectFinancialTransitionRequest request,
        bool close, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason)) return BadRequest("Reason is required.");
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync($"SRProjectFinancial:{id}", cancellationToken);
        var project = await db.Projects.FindAsync([id], cancellationToken);
        if (project is null) return NotFound();
        if (close)
        {
            var check = await ProjectClosingCheck.ReadAsync(db, stock, project, cancellationToken, environment.IsEnvironment("Testing"));
            if (!check.CanClose) return Conflict(string.Join(" ", check.Blockers));
        }
        else if (!project.FinanciallyClosedUtc.HasValue)
            return Conflict("Project is not financially closed.");

        var now = DateTime.UtcNow;
        project.FinanciallyClosedUtc = close ? now : null;
        // Financial reopening does not reopen site operations.
        db.ProjectFinancialEvents.Add(new ProjectFinancialEvent
        {
            ProjectId = id, Action = close ? "Closed" : "Reopened", Reason = request.Reason.Trim(),
            PerformedByUserId = userId.Value, PerformedUtc = now
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private bool ValidateText(ProjectRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            ModelState.AddModelError(nameof(request.Name), "Project name is required.");
        return ModelState.IsValid;
    }

    private static void Apply(Project project, ProjectRequest request, Customer customer)
    {
        project.Code = request.Code.Trim().ToUpperInvariant();
        project.Name = request.Name.Trim();
        project.CustomerId = customer.Id;
        project.Customer = customer;
        project.Location = request.Location?.Trim() ?? "";
        project.ManagerName = request.ManagerName?.Trim() ?? "";
        project.ContractValue = request.ContractValue ?? 0m;
        project.ProgressPercentage = request.ProgressPercentage;
    }

    private static ProjectResponse Map(Project project) =>
        new(project.Id, project.Code, project.Name, project.Customer.Name,
            project.Location, project.ManagerName, project.ContractValue,
            project.ProgressPercentage, project.IsActive, project.CustomerId, project.FinanciallyClosedUtc);

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
