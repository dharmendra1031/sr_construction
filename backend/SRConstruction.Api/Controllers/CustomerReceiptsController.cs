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
[Route("api/customer-receipts")]
public sealed class CustomerReceiptsController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<CustomerReceiptResponse>>> List(
        [FromQuery] int? customerId, [FromQuery] int? raBillId, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (customerId is <= 0 || raBillId is <= 0 ||
            page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Invalid receipt filters.");

        var query = db.CustomerReceipts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Reference.Contains(term) || x.Issue.CustomerName.Contains(term) || x.Issue.RaBill.BillNumber.Contains(term));
        }
        if (customerId.HasValue)
            query = query.Where(x => x.Issue.CustomerId == customerId.Value);
        if (raBillId.HasValue)
            query = query.Where(x => x.Issue.RaBillId == raBillId.Value);

        var total = await query.CountAsync(cancellationToken);
        var records = await WithDetails(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<CustomerReceiptResponse>(
            records.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CustomerReceiptResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var receipt = await WithDetails(db.CustomerReceipts.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return receipt is null ? NotFound() : Ok(Map(receipt));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public async Task<ActionResult<CustomerReceiptResponse>> Post(
        CustomerReceiptRequest request, CancellationToken cancellationToken)
    {
        if (request.ReceiptDate == default ||
            string.IsNullOrWhiteSpace(request.Reference) ||
            request.Amount != decimal.Round(request.Amount, 2))
            return BadRequest("Valid date, reference and two-decimal amount are required.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRRaBill:{request.RaBillId}", cancellationToken);
        await posting.LockAsync($"SRMoney:{request.MoneyAccountId}", cancellationToken);

        var issue = await db.RaBillIssues
            .Include(x => x.RaBill)
            .Include(x => x.CreditNotes)
            .Include(x => x.Receipts).ThenInclude(x => x.Reversal)
            .FirstOrDefaultAsync(x => x.RaBillId == request.RaBillId,
                cancellationToken);
        if (issue is null)
            return Conflict("Only an issued RA bill can receive customer payments.");

        var account = await db.MoneyAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.MoneyAccountId, cancellationToken);
        if (account is null)
            return BadRequest("Money account does not exist.");
        if (!account.IsActive)
            return Conflict("Money account is inactive.");
        if (request.ReceiptDate < account.OpeningDate ||
            request.ReceiptDate < issue.RaBill.BillDate)
            return Conflict("Receipt date cannot precede account opening or RA bill date.");

        var remaining = issue.Amount - issue.CreditNotes.Sum(x => x.Amount)
            - issue.Receipts.Where(x => x.Reversal is null).Sum(x => x.Amount);
        if (request.Amount > remaining)
            return Conflict("Receipt exceeds outstanding RA bill amount.");

        var reference = request.Reference.Trim().ToUpperInvariant();
        if (await db.CustomerReceipts.AnyAsync(
                x => x.Reference == reference, cancellationToken))
            return Conflict("Customer receipt reference already exists.");

        var receipt = new CustomerReceipt
        {
            RaBillIssueId = issue.Id,
            MoneyAccountId = account.Id,
            Reference = reference,
            ReceiptDate = request.ReceiptDate,
            Amount = request.Amount,
            Notes = request.Notes?.Trim() ?? "",
            PostedUtc = DateTime.UtcNow,
            PostedByUserId = userId.Value
        };
        db.CustomerReceipts.Add(receipt);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Customer receipt reference already exists.");
        }

        receipt.Issue = issue;
        receipt.Account = account;
        return CreatedAtAction(nameof(Get), new { id = receipt.Id }, Map(receipt));
    }

    private static IQueryable<CustomerReceipt> WithDetails(
        IQueryable<CustomerReceipt> query) =>
        query.Include(x => x.Account).Include(x => x.Reversal)
            .Include(x => x.Issue).ThenInclude(x => x.RaBill);

    private static CustomerReceiptResponse Map(CustomerReceipt receipt) =>
        new(receipt.Id, receipt.Issue.RaBillId,
            receipt.Issue.RaBill.BillNumber,
            receipt.Issue.CustomerId, receipt.Issue.CustomerName,
            receipt.MoneyAccountId, receipt.Account.Name,
            receipt.Reference, receipt.ReceiptDate, receipt.Amount,
            receipt.Notes, receipt.PostedUtc, receipt.Reversal is not null,
            receipt.Reversal?.ReversalDate, receipt.Reversal?.Reason);
}
