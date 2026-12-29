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

[ApiController]
[Authorize]
[Route("api/ra-bills")]
public sealed class RaBillsController(ConstructionDbContext db, StockPostingService posting, IHostEnvironment environment) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<RaBillResponse>>> List(
        [FromQuery] int? projectId, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (projectId is <= 0 || page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
            (status is not null && status is not ("Draft" or "Issued")))
            return BadRequest("Invalid filters or pagination.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var query = db.RaBills.AsNoTracking();
        if (status == "Draft") query = query.Where(x => x.Issue == null);
        if (status == "Issued") query = query.Where(x => x.Issue != null);
        if (projectId.HasValue)
            query = query.Where(x => x.ProjectId == projectId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.BillNumber.Contains(term) ||
                                     x.Project.Name.Contains(term) ||
                                     (x.Issue != null && x.Issue.CustomerName.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);
        var bills = await WithDetails(query)
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(new PagedResult<RaBillResponse>(
            bills.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RaBillResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var bill = await WithDetails(db.RaBills.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return bill is null ? NotFound() : Ok(Map(bill));
    }

    [Authorize(Roles = UserRoles.ProjectEditors)]
    [HttpPost]
    public async Task<ActionResult<RaBillResponse>> Create(
        RaBillDraftRequest request, CancellationToken cancellationToken)
    {
        if (!environment.IsEnvironment("Testing"))
            return StatusCode(StatusCodes.Status410Gone, "RA billing is retired. Use Customer Ledger Cash In / Cash Out.");
        if (request.IssueNow && !User.IsInRole(UserRoles.Admin))
            return Forbid();
        if (request.IssueNow && (!request.MeasurementVerified || !request.ExpectedCustomerId.HasValue))
            return BadRequest("Confirm the measured work and project client before issuing this bill.");

        if (request.BillDate == default || request.PeriodStart == default ||
            request.PeriodEnd == default || request.PeriodStart > request.PeriodEnd ||
            request.PeriodEnd > request.BillDate ||
            string.IsNullOrWhiteSpace(request.BillNumber) ||
            request.Lines is not { Count: >= 1 and <= 50 } || request.Lines.Any(x => x is null))
            return BadRequest("Bill number, period, date and 1–50 work lines are required.");

        if (request.Lines.Any(line =>
            string.IsNullOrWhiteSpace(line.Unit) ||
            line.Quantity != decimal.Round(line.Quantity, 3) ||
            line.Rate != decimal.Round(line.Rate, 2)))
            return BadRequest("Work lines require a unit, quantity with up to 3 decimal places, and rate with up to 2 decimal places.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRProjectFinancial:{request.ProjectId}", cancellationToken);
        var project = await db.Projects.AsNoTracking().Include(x => x.Customer)
            .FirstOrDefaultAsync(x => x.Id == request.ProjectId, cancellationToken);
        if (project is null)
            return BadRequest("Project does not exist.");
        if (project.FinanciallyClosedUtc.HasValue)
            return Conflict("Project is financially closed.");
        if (!project.Customer.IsActive)
            return Conflict("Project client is inactive.");
        if (request.IssueNow && request.ExpectedCustomerId != project.CustomerId)
            return Conflict("Project client changed. Refresh the project before issuing.");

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
                Description = x.Description?.Trim() ?? "",
                Unit = x.Unit.Trim(),
                Quantity = x.Quantity,
                Rate = x.Rate
            }).ToList()
        };
        // A new direct issue belongs to the same transaction and EF graph as
        // the bill. Any rejection leaves neither a draft nor a receivable.
        if (request.IssueNow)
        {
            if (BillAmount(bill) <= 0)
                return Conflict("RA bill must contain billable measured work.");
            bill.Issue = NewIssue(bill, project.Customer, userId.Value);
        }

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

        await transaction.CommitAsync(cancellationToken);
        bill.Project = project;
        return CreatedAtAction(nameof(Get), new { id = bill.Id }, Map(bill));
    }


    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("{id:int}/issue")]
    public async Task<ActionResult<RaBillIssueResponse>> Issue(
        int id, RaBillIssueRequest request, CancellationToken cancellationToken)
    {
        if (!environment.IsEnvironment("Testing"))
            return StatusCode(StatusCodes.Status410Gone, "RA billing is retired. Existing drafts are history only.");
        if (!request.MeasurementVerified)
            return BadRequest("Confirm the measured work before issuing this bill.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var projectIds = await ProjectFinancialLock.BillProjectIdsAsync(db, [id], cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await ProjectFinancialLock.LockProjectsAsync(posting, projectIds, cancellationToken);
        await posting.LockAsync($"SRRaBill:{id}", cancellationToken);

        var bill = await db.RaBills.Include(x => x.Project)
            .Include(x => x.Lines).Include(x => x.Issue)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (bill is null)
            return NotFound();
        if (bill.Project.FinanciallyClosedUtc.HasValue)
            return Conflict("Project is financially closed.");
        if (bill.Issue is not null)
            return Conflict("RA bill has already been issued.");
        if (request.CustomerId.HasValue && request.CustomerId.Value != bill.Project.CustomerId)
            return Conflict("RA bill customer must match the project client.");

        var customer = await db.Customers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == bill.Project.CustomerId, cancellationToken);
        if (customer is null)
            return BadRequest("Customer does not exist.");
        if (!customer.IsActive)
            return Conflict("Customer is inactive.");

        if (BillAmount(bill) <= 0)
            return Conflict("RA bill must contain billable measured work.");

        var issue = NewIssue(bill, customer, userId.Value);
        db.RaBillIssues.Add(issue);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("RA bill has already been issued.");
        }

        return CreatedAtAction(nameof(GetIssue), new { id = issue.Id },
            new RaBillIssueResponse(issue.Id, id, issue.CustomerId,
                issue.CustomerName, issue.Amount, issue.IssuedUtc));
    }

    [HttpGet("issues/{id:int}")]
    public async Task<ActionResult<RaBillIssueResponse>> GetIssue(
        int id, CancellationToken cancellationToken)
    {
        var issue = await db.RaBillIssues.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return issue is null ? NotFound() : Ok(new RaBillIssueResponse(
            issue.Id, issue.RaBillId, issue.CustomerId,
            issue.CustomerName, issue.Amount, issue.IssuedUtc));
    }

    private static decimal BillAmount(RaBill bill) => bill.Lines.Sum(x =>
        decimal.Round(x.Quantity * x.Rate, 2, MidpointRounding.AwayFromZero));

    private static RaBillIssue NewIssue(RaBill bill, Customer customer, int userId) => new()
    {
        RaBillId = bill.Id,
        CustomerId = customer.Id,
        CustomerName = customer.Name,
        Amount = BillAmount(bill),
        IssuedUtc = DateTime.UtcNow,
        IssuedByUserId = userId
    };

    private static IQueryable<RaBill> WithDetails(IQueryable<RaBill> query) =>
        query.Include(x => x.Project).ThenInclude(x => x.Customer).Include(x => x.Lines)
            .Include(x => x.Issue).ThenInclude(x => x!.CreditNotes)
            .Include(x => x.Issue).ThenInclude(x => x!.Receipts)
                .ThenInclude(x => x.Reversal)
            .AsSplitQuery();

    internal static RaBillResponse Map(RaBill bill)
    {
        var lines = bill.Lines.OrderBy(x => x.Id)
            .Select(x => new RaBillLineResponse(
                x.Id, x.Description, x.Unit, x.Quantity, x.Rate,
                decimal.Round(x.Quantity * x.Rate, 2,
                    MidpointRounding.AwayFromZero))).ToList();

        return new RaBillResponse(
            bill.Id, bill.ProjectId, bill.Project.Name,
            bill.Issue?.CustomerName ?? bill.Project.Customer.Name, bill.BillNumber, bill.BillDate,
            bill.PeriodStart, bill.PeriodEnd, bill.Notes,
            bill.Issue is null ? "Draft" : "Issued",
            bill.Issue?.Amount ?? lines.Sum(x => x.Amount), bill.CreatedUtc, lines,
            bill.Issue?.CustomerId, bill.Issue?.CustomerName,
            bill.Issue?.IssuedUtc,
            bill.Issue?.CreditNotes.Sum(x => x.Amount) ?? 0,
            bill.Issue is null ? null :
                bill.Issue.Amount - bill.Issue.CreditNotes.Sum(x => x.Amount)
                    - bill.Issue.Receipts.Where(x => x.Reversal is null)
                        .Sum(x => x.Amount), bill.Project.CustomerId);
    }
}
