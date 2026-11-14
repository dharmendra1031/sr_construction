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
[Route("api/ra-bills")]
public sealed class RaBillsController(ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<RaBillResponse>>> List(
        [FromQuery] int? projectId, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (projectId is <= 0 || page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Invalid filters or pagination.");

        var query = db.RaBills.AsNoTracking();
        if (projectId.HasValue)
            query = query.Where(x => x.ProjectId == projectId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.BillNumber.Contains(term) ||
                                     x.Project.Name.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var bills = await WithDetails(query)
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<RaBillResponse>(
            bills.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RaBillResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var bill = await WithDetails(db.RaBills.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return bill is null ? NotFound() : Ok(Map(bill));
    }

    [Authorize(Roles = UserRoles.ProjectEditors)]
    [HttpPost]
    public async Task<ActionResult<RaBillResponse>> Create(
        RaBillDraftRequest request, CancellationToken cancellationToken)
    {
        if (request.BillDate == default || request.PeriodStart == default ||
            request.PeriodEnd == default || request.PeriodStart > request.PeriodEnd ||
            request.PeriodEnd > request.BillDate ||
            string.IsNullOrWhiteSpace(request.BillNumber) ||
            request.Lines is not { Count: >= 1 and <= 50 })
            return BadRequest("Bill number, period, date and 1–50 work lines are required.");

        if (request.Lines.Any(line =>
            string.IsNullOrWhiteSpace(line.Description) ||
            string.IsNullOrWhiteSpace(line.Unit) ||
            line.Quantity != decimal.Round(line.Quantity, 3) ||
            line.Rate != decimal.Round(line.Rate, 2)))
            return BadRequest("Work lines require description, unit, 3-decimal quantity and 2-decimal rate.");

        var project = await db.Projects.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.ProjectId, cancellationToken);
        if (project is null)
            return BadRequest("Project does not exist.");
        if (!project.IsActive)
            return Conflict("Project must be active.");

        var billNumber = request.BillNumber.Trim().ToUpperInvariant();
        if (await db.RaBills.AnyAsync(
                x => x.ProjectId == request.ProjectId &&
                     x.BillNumber == billNumber, cancellationToken))
            return Conflict("RA bill number already exists for this project.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var bill = new RaBill
        {
            ProjectId = request.ProjectId,
            BillNumber = billNumber,
            BillDate = request.BillDate,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            Notes = request.Notes?.Trim() ?? "",
            CreatedUtc = DateTime.UtcNow,
            CreatedByUserId = userId.Value,
            Lines = request.Lines.Select(x => new RaBillLine
            {
                Description = x.Description.Trim(),
                Unit = x.Unit.Trim(),
                Quantity = x.Quantity,
                Rate = x.Rate
            }).ToList()
        };
        db.RaBills.Add(bill);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("RA bill number already exists for this project.");
        }

        bill.Project = project;
        return CreatedAtAction(nameof(Get), new { id = bill.Id }, Map(bill));
    }

    private static IQueryable<RaBill> WithDetails(IQueryable<RaBill> query) =>
        query.Include(x => x.Project).Include(x => x.Lines);

    private static RaBillResponse Map(RaBill bill)
    {
        var lines = bill.Lines.OrderBy(x => x.Id)
            .Select(x => new RaBillLineResponse(
                x.Id, x.Description, x.Unit, x.Quantity, x.Rate,
                decimal.Round(x.Quantity * x.Rate, 2,
                    MidpointRounding.AwayFromZero))).ToList();

        return new RaBillResponse(
            bill.Id, bill.ProjectId, bill.Project.Name,
            bill.Project.ClientName, bill.BillNumber, bill.BillDate,
            bill.PeriodStart, bill.PeriodEnd, bill.Notes, "Draft",
            lines.Sum(x => x.Amount), bill.CreatedUtc, lines);
    }
}
