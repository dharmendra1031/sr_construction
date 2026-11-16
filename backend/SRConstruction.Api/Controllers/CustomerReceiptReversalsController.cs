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
[Route("api/customer-receipt-reversals")]
public sealed class CustomerReceiptReversalsController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<CustomerReceiptReversalResponse>>> List(
        [FromQuery] int? customerReceiptId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (customerReceiptId is <= 0 || page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Invalid filter or pagination.");

        var query = db.CustomerReceiptReversals.AsNoTracking();
        if (customerReceiptId.HasValue)
            query = query.Where(x => x.CustomerReceiptId == customerReceiptId.Value);

        var total = await query.CountAsync(cancellationToken);
        var reversals = await WithReceipt(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<CustomerReceiptReversalResponse>(
            reversals.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CustomerReceiptReversalResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var reversal = await WithReceipt(db.CustomerReceiptReversals.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return reversal is null ? NotFound() : Ok(Map(reversal));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("receipt/{receiptId:int}")]
    public async Task<ActionResult<CustomerReceiptReversalResponse>> Reverse(
        int receiptId, CustomerReceiptReversalRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ReversalDate == default ||
            string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest("Reversal date and reason are required.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var original = await db.CustomerReceipts.AsNoTracking()
            .Where(x => x.Id == receiptId)
            .Select(x => new
            {
                x.Issue.RaBillId,
                x.MoneyAccountId
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (original is null)
            return NotFound();

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRRaBill:{original.RaBillId}", cancellationToken);
        await posting.LockAsync($"SRMoney:{original.MoneyAccountId}", cancellationToken);

        var receipt = await db.CustomerReceipts
            .Include(x => x.Reversal).Include(x => x.Issue)
            .FirstOrDefaultAsync(x => x.Id == receiptId, cancellationToken);
        if (receipt is null)
            return NotFound();
        if (receipt.Reversal is not null)
            return Conflict("Customer receipt is already reversed.");
        if (request.ReversalDate < receipt.ReceiptDate)
            return Conflict("Reversal date cannot precede the receipt date.");

        var account = await db.MoneyAccounts.AsNoTracking()
            .FirstAsync(x => x.Id == receipt.MoneyAccountId, cancellationToken);
        var balances = await MoneyAccountBalance.ReadAsync(db, [account],
            cancellationToken);
        if (balances[account.Id] < receipt.Amount)
            return Conflict("Insufficient account balance to reverse this receipt.");

        var reversal = new CustomerReceiptReversal
        {
            CustomerReceiptId = receipt.Id,
            ReversalDate = request.ReversalDate,
            Reason = request.Reason.Trim(),
            PostedUtc = DateTime.UtcNow,
            PostedByUserId = userId.Value
        };
        db.CustomerReceiptReversals.Add(reversal);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Customer receipt is already reversed.");
        }

        reversal.Receipt = receipt;
        return CreatedAtAction(nameof(Get), new { id = reversal.Id }, Map(reversal));
    }

    private static IQueryable<CustomerReceiptReversal> WithReceipt(
        IQueryable<CustomerReceiptReversal> query) =>
        query.Include(x => x.Receipt).ThenInclude(x => x.Issue);

    private static CustomerReceiptReversalResponse Map(
        CustomerReceiptReversal reversal)
    {
        var receipt = reversal.Receipt;
        return new CustomerReceiptReversalResponse(
            reversal.Id, receipt.Id, receipt.Issue.RaBillId,
            receipt.MoneyAccountId, receipt.Reference, receipt.Amount,
            reversal.ReversalDate, reversal.Reason, reversal.PostedUtc);
    }
}
