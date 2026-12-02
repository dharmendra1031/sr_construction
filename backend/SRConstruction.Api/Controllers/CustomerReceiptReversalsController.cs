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
        if (customerReceiptId is <= 0 || page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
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

        var original = await db.CustomerReceipts.AsNoTracking().Where(x => x.Id == receiptId)
            .Select(x => new { x.VoucherId, x.MoneyAccountId }).FirstOrDefaultAsync(cancellationToken);
        if (original is null) return NotFound();
        if (original.VoucherId.HasValue) return Conflict("Reverse the complete receipt voucher from its register.");
        // Posted allocations are immutable. Lock every affected bill before the money account.
        var billIds = await db.CustomerReceipts.AsNoTracking().Where(x => x.Id == receiptId || x.VoucherId == receiptId)
            .Select(x => x.Issue.RaBillId).Distinct().OrderBy(x => x).ToListAsync(cancellationToken);
        var projectIds = await ProjectFinancialLock.BillProjectIdsAsync(db, billIds, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await ProjectFinancialLock.LockProjectsAsync(posting, projectIds, cancellationToken);
        foreach (var id in billIds) await posting.LockAsync($"SRRaBill:{id}", cancellationToken);
        await posting.LockAsync($"SRMoney:{original.MoneyAccountId}", cancellationToken);
        var receipts = await db.CustomerReceipts.Include(x => x.Reversal).Include(x => x.Issue)
            .Where(x => x.Id == receiptId || x.VoucherId == receiptId).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        if (await ProjectFinancialLock.AnyBillClosedAsync(db, receipts.Select(x => x.Issue.RaBillId), cancellationToken))
            return Conflict(ProjectFinancialLock.Message);
        if (receipts.Count == 0) return NotFound();
        if (receipts.Any(x => x.Reversal is not null)) return Conflict("Customer receipt is already reversed.");
        if (receipts.Any(x => x.MoneyAccountId != original.MoneyAccountId || request.ReversalDate < x.ReceiptDate))
            return Conflict("Invalid voucher account or reversal date.");
        var account = await db.MoneyAccounts.AsNoTracking().FirstAsync(x => x.Id == original.MoneyAccountId, cancellationToken);
        var balances = await MoneyAccountBalance.ReadAsync(db, [account], cancellationToken);
        if (balances[account.Id] < receipts.Sum(x => x.Amount))
            return Conflict("Insufficient account balance to reverse this receipt.");
        var now = DateTime.UtcNow;
        var reversals = receipts.Select(receipt => new CustomerReceiptReversal
        {
            CustomerReceiptId = receipt.Id, Receipt = receipt, ReversalDate = request.ReversalDate,
            Reason = request.Reason.Trim(), PostedUtc = now, PostedByUserId = userId.Value
        }).ToList();
        db.CustomerReceiptReversals.AddRange(reversals);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Customer receipt is already reversed.");
        }
        var reversal = reversals[0];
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
