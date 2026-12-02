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
[Route("api/sales-credit-notes")]
public sealed class SalesCreditNotesController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SalesCreditNoteResponse>>> List(
        [FromQuery] int? customerId, [FromQuery] int? raBillId,
        [FromQuery] string? search, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
            customerId is <= 0 || raBillId is <= 0)
            return BadRequest("Invalid search filters or pagination.");

        var query = db.SalesCreditNotes.AsNoTracking();
        if (customerId.HasValue)
            query = query.Where(x => x.Issue.CustomerId == customerId.Value);
        if (raBillId.HasValue)
            query = query.Where(x => x.Issue.RaBillId == raBillId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.CreditNumber.Contains(term) ||
                x.Issue.RaBill.BillNumber.Contains(term) ||
                x.Issue.CustomerName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var notes = await WithDetails(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<SalesCreditNoteResponse>(
            notes.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SalesCreditNoteResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var note = await WithDetails(db.SalesCreditNotes.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return note is null ? NotFound() : Ok(Map(note));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost]
    public async Task<ActionResult<SalesCreditNoteResponse>> Create(
        SalesCreditNoteRequest request, CancellationToken cancellationToken)
    {
        if (request.CreditDate == default ||
            string.IsNullOrWhiteSpace(request.CreditNumber) ||
            string.IsNullOrWhiteSpace(request.Reason) ||
            request.Amount != decimal.Round(request.Amount, 2) ||
            request.Amount <= 0)
            return BadRequest("Credit date, number, reason and positive two-decimal amount are required.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var projectIds = await ProjectFinancialLock.BillProjectIdsAsync(db, [request.RaBillId], cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await ProjectFinancialLock.LockProjectsAsync(posting, projectIds, cancellationToken);
        await posting.LockAsync($"SRRaBill:{request.RaBillId}", cancellationToken);

        var issue = await db.RaBillIssues
            .Include(x => x.RaBill).ThenInclude(x => x.Project)
            .Include(x => x.CreditNotes)
            .Include(x => x.Receipts).ThenInclude(x => x.Reversal)
            .FirstOrDefaultAsync(x => x.RaBillId == request.RaBillId,
                cancellationToken);
        if (issue is null)
            return Conflict("An RA bill must be issued before credit can be recorded.");
        if (issue.RaBill.Project.FinanciallyClosedUtc.HasValue)
            return Conflict(ProjectFinancialLock.Message);
        if (request.CreditDate < issue.RaBill.BillDate)
            return Conflict("Credit date cannot precede the original RA invoice date.");

        var previousCredits = issue.CreditNotes.Sum(x => x.Amount);
        var received = issue.Receipts.Where(x => x.Reversal is null)
            .Sum(x => x.Amount);
        if (request.Amount > issue.Amount - previousCredits - received)
            return Conflict("Credit exceeds the unpaid issued bill value.");

        var creditNumber = request.CreditNumber.Trim().ToUpperInvariant();
        if (await db.SalesCreditNotes.AnyAsync(
            x => x.CreditNumber == creditNumber, cancellationToken))
            return Conflict("Credit note number already exists.");

        var note = new SalesCreditNote
        {
            RaBillIssueId = issue.Id,
            CreditNumber = creditNumber,
            CreditDate = request.CreditDate,
            Amount = request.Amount,
            Reason = request.Reason.Trim(),
            PostedUtc = DateTime.UtcNow,
            PostedByUserId = userId.Value
        };
        db.SalesCreditNotes.Add(note);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Credit note number already exists.");
        }

        note.Issue = issue;
        return CreatedAtAction(nameof(Get), new { id = note.Id }, Map(note));
    }

    private static IQueryable<SalesCreditNote> WithDetails(
        IQueryable<SalesCreditNote> query) =>
        query.Include(x => x.Issue).ThenInclude(x => x.RaBill)
                .ThenInclude(x => x.Project);

    private static SalesCreditNoteResponse Map(SalesCreditNote note)
    {
        var issue = note.Issue;
        return new SalesCreditNoteResponse(
            note.Id, issue.RaBillId, issue.RaBill.BillNumber,
            issue.CustomerId, issue.CustomerName,
            issue.RaBill.ProjectId, issue.RaBill.Project.Name,
            note.CreditNumber, note.CreditDate, note.Amount,
            note.Reason, note.PostedUtc);
    }
}
