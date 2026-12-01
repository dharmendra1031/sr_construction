using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/projects")]
public sealed class ProjectsController(ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProjectResponse>>> List(
        [FromQuery] string? search, [FromQuery] bool? active,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Page must be positive and pageSize must be between 1 and 100.");

        var query = db.Projects.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) ||
                                     x.Name.Contains(term) ||
                                     (x.Customer != null ? x.Customer.Name : x.ClientName).Contains(term));
        }

        if (active.HasValue)
            query = query.Where(x => x.IsActive == active.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ProjectResponse(x.Id, x.Code, x.Name, x.Customer != null ? x.Customer.Name : x.ClientName,
                x.Location, x.ManagerName, x.ContractValue, x.ProgressPercentage, x.IsActive, x.CustomerId))
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<ProjectResponse>(items, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProjectResponse>> Get(int id, CancellationToken cancellationToken)
    {
        var project = await db.Projects.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new ProjectResponse(x.Id, x.Code, x.Name, x.Customer != null ? x.Customer.Name : x.ClientName,
                x.Location, x.ManagerName, x.ContractValue, x.ProgressPercentage, x.IsActive, x.CustomerId))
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

        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Projects.AnyAsync(x => x.Code == code, cancellationToken))
            return Conflict("Project code already exists.");

        var customer = request.CustomerId is int customerId
            ? await db.Customers.FindAsync([customerId], cancellationToken) : null;
        if (request.CustomerId.HasValue && (customer is null || !customer.IsActive))
            return Conflict("Select an existing active client.");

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
        var project = await db.Projects.FindAsync([id], cancellationToken);
        if (project is null)
            return NotFound();

        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Projects.AnyAsync(x => x.Id != id && x.Code == code, cancellationToken))
            return Conflict("Project code already exists.");

        // Keep the established link when a legacy API client omits CustomerId.
        var selectedId = request.CustomerId ?? project.CustomerId;
        var customer = selectedId is int customerId
            ? await db.Customers.FindAsync([customerId], cancellationToken) : null;
        if (selectedId.HasValue && (customer is null || (!customer.IsActive && selectedId != project.CustomerId)))
            return Conflict("Select an existing active client.");
        if (selectedId != project.CustomerId)
        {
            var issuedCustomers = await db.RaBillIssues.Where(x => x.RaBill.ProjectId == id)
                .Select(x => x.CustomerId).Distinct().ToListAsync(cancellationToken);
            if (project.CustomerId.HasValue && issuedCustomers.Count > 0 ||
                issuedCustomers.Any(x => x != selectedId))
                return Conflict("Client cannot be changed after billing. Review historical invoices before linking.");
        }
        else if (!selectedId.HasValue && project.ClientName != request.ClientName.Trim() &&
            await db.RaBillIssues.AnyAsync(x => x.RaBill.ProjectId == id, cancellationToken))
            return Conflict("Client cannot be changed after billing.");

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
        var project = await db.Projects.FindAsync([id], cancellationToken);
        if (project is null)
            return NotFound();

        if (!request.IsActive &&
            await db.Sites.AnyAsync(x => x.ProjectId == id && x.IsActive, cancellationToken))
            return Conflict("Deactivate all project sites before deactivating the project.");

        project.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private bool ValidateText(ProjectRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            ModelState.AddModelError(nameof(request.Code), "Project code is required.");
        if (string.IsNullOrWhiteSpace(request.Name))
            ModelState.AddModelError(nameof(request.Name), "Project name is required.");
        if (!request.CustomerId.HasValue && string.IsNullOrWhiteSpace(request.ClientName))
            ModelState.AddModelError(nameof(request.ClientName), "Client name is required.");
        if (string.IsNullOrWhiteSpace(request.Location))
            ModelState.AddModelError(nameof(request.Location), "Location is required.");
        if (string.IsNullOrWhiteSpace(request.ManagerName))
            ModelState.AddModelError(nameof(request.ManagerName), "Manager name is required.");
        return ModelState.IsValid;
    }

    private static void Apply(Project project, ProjectRequest request, Customer? customer)
    {
        project.Code = request.Code.Trim().ToUpperInvariant();
        project.Name = request.Name.Trim();
        project.CustomerId = customer?.Id;
        project.Customer = customer;
        project.ClientName = customer?.Name ?? request.ClientName.Trim();
        project.Location = request.Location.Trim();
        project.ManagerName = request.ManagerName.Trim();
        project.ContractValue = request.ContractValue;
        project.ProgressPercentage = request.ProgressPercentage;
    }

    private static ProjectResponse Map(Project project) =>
        new(project.Id, project.Code, project.Name, project.ClientName,
            project.Location, project.ManagerName, project.ContractValue,
            project.ProgressPercentage, project.IsActive, project.CustomerId);

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
