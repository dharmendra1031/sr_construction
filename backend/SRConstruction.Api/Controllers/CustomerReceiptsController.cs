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
            page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid receipt filters.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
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
        await transaction.CommitAsync(cancellationToken);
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

    [HttpGet("vouchers")]
    public async Task<ActionResult<PagedResult<CustomerReceiptVoucherResponse>>> ListVouchers(
        [FromQuery] int? customerId, [FromQuery] int? raBillId, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (customerId is <= 0 || raBillId is <= 0 || page < 1 || pageSize is < 1 or > 100 ||
            (long)(page - 1) * pageSize > int.MaxValue) return BadRequest("Invalid receipt filters.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var all = db.CustomerReceipts.AsNoTracking();
        var matching = all;
        if (customerId.HasValue) matching = matching.Where(x => x.Issue.CustomerId == customerId);
        if (raBillId.HasValue) matching = matching.Where(x => x.Issue.RaBillId == raBillId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            matching = matching.Where(x => x.Reference.Contains(term) || x.Issue.CustomerName.Contains(term) || x.Issue.RaBill.BillNumber.Contains(term));
        }
        var roots = matching.Select(x => x.VoucherId ?? x.Id).Distinct();
        var total = await roots.CountAsync(cancellationToken);
        var ids = await roots.OrderByDescending(x => x).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var rows = await WithDetails(all.Where(x => ids.Contains(x.Id) ||
            (x.VoucherId.HasValue && ids.Contains(x.VoucherId.Value)))).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var groups = rows.ToLookup(x => x.VoucherId ?? x.Id);
        return Ok(new PagedResult<CustomerReceiptVoucherResponse>(
            ids.Select(id => MapVoucher(groups[id].ToList())).ToList(), total, page, pageSize));
    }

    [HttpGet("vouchers/{id:int}")]
    public async Task<ActionResult<CustomerReceiptVoucherResponse>> GetVoucher(int id, CancellationToken cancellationToken)
    {
        var rows = await ReadVoucher(id, cancellationToken);
        return rows.Count == 0 || rows[0].Id != id || rows[0].VoucherId != null ? NotFound() : Ok(MapVoucher(rows));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public async Task<ActionResult<CustomerReceiptResponse>> Post(CustomerReceiptRequest request, CancellationToken cancellationToken)
    {
        var (error, rows) = await PostCore(request.MoneyAccountId, request.Reference, request.ReceiptDate, request.Notes,
            [new CustomerReceiptLineRequest { RaBillId = request.RaBillId, Amount = request.Amount }], cancellationToken);
        if (error is not null) return error;
        return CreatedAtAction(nameof(Get), new { id = rows![0].Id }, Map(rows[0]));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost("vouchers")]
    public async Task<ActionResult<CustomerReceiptVoucherResponse>> PostVoucher(CustomerReceiptVoucherRequest request, CancellationToken cancellationToken)
    {
        var (error, rows) = await PostCore(request.MoneyAccountId, request.Reference, request.ReceiptDate,
            request.Notes, request.Lines, cancellationToken);
        if (error is not null) return error;
        var voucher = MapVoucher(rows!);
        return CreatedAtAction(nameof(GetVoucher), new { id = voucher.Id }, voucher);
    }

    private async Task<(ActionResult? Error, List<CustomerReceipt>? Rows)> PostCore(
        int accountId, string reference, DateOnly date, string? notes, List<CustomerReceiptLineRequest> lines, CancellationToken cancellationToken)
    {
        if (accountId <= 0 || date == default || string.IsNullOrWhiteSpace(reference) || reference.Length > 100 ||
            notes?.Length > 300 || lines is null || lines.Count is < 1 or > 50 ||
            lines.Any(x => x is null || x.RaBillId <= 0 || x.Amount is < 0.01m or > 1000000000000m ||
                x.Amount != decimal.Round(x.Amount, 2)) || lines.Select(x => x.RaBillId).Distinct().Count() != lines.Count)
            return (BadRequest("Select an account, date, reference and 1–50 distinct bills with valid amounts."), null);
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return (Unauthorized(), null);
        reference = reference.Trim().ToUpperInvariant();
        var ids = lines.Select(x => x.RaBillId).OrderBy(x => x).ToArray();
        var projectIds = await ProjectFinancialLock.BillProjectIdsAsync(db, ids, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await ProjectFinancialLock.LockProjectsAsync(posting, projectIds, cancellationToken);
        await posting.LockAsync($"SRReceiptReference:{reference}", cancellationToken);
        foreach (var id in ids) await posting.LockAsync($"SRRaBill:{id}", cancellationToken);
        await posting.LockAsync($"SRMoney:{accountId}", cancellationToken);
        var account = await db.MoneyAccounts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == accountId, cancellationToken);
        if (account is null) return (BadRequest("Money account does not exist."), null);
        if (!account.IsActive) return (Conflict("Money account is inactive."), null);
        if (date < account.OpeningDate) return (Conflict("Receipt date cannot precede account opening."), null);
        if (await db.CustomerReceipts.AnyAsync(x => x.Reference == reference, cancellationToken))
            return (Conflict("Customer receipt reference already exists."), null);
        var issues = await db.RaBillIssues.Include(x => x.RaBill).Include(x => x.CreditNotes)
            .Include(x => x.Receipts).ThenInclude(x => x.Reversal).AsSplitQuery()
            .Where(x => ids.Contains(x.RaBillId)).ToListAsync(cancellationToken);
        if (await ProjectFinancialLock.AnyBillClosedAsync(db, ids, cancellationToken))
            return (Conflict(ProjectFinancialLock.Message), null);
        if (issues.Count != ids.Length) return (Conflict("Only issued RA bills can receive payments."), null);
        if (issues.Select(x => x.CustomerId).Distinct().Count() != 1)
            return (Conflict("All bills must belong to the same customer."), null);
        var rows = new List<CustomerReceipt>();
        var now = DateTime.UtcNow;
        foreach (var line in lines)
        {
            var issue = issues.Single(x => x.RaBillId == line.RaBillId);
            if (date < issue.RaBill.BillDate) return (Conflict("Receipt date cannot precede the RA bill date."), null);
            var remaining = issue.Amount - issue.CreditNotes.Sum(x => x.Amount)
                - issue.Receipts.Where(x => x.Reversal is null).Sum(x => x.Amount);
            if (line.Amount > remaining) return (Conflict("Receipt exceeds outstanding RA bill amount."), null);
            rows.Add(new CustomerReceipt { RaBillIssueId = issue.Id, MoneyAccountId = account.Id,
                Reference = reference, ReceiptDate = date, Amount = line.Amount, Notes = notes?.Trim() ?? "",
                PostedUtc = now, PostedByUserId = userId.Value });
        }
        try
        {
            db.CustomerReceipts.Add(rows[0]);
            await db.SaveChangesAsync(cancellationToken);
            foreach (var row in rows.Skip(1)) { row.VoucherId = rows[0].Id; db.CustomerReceipts.Add(row); }
            await db.SaveChangesAsync(cancellationToken);
            var saved = await ReadVoucher(rows[0].Id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (null, saved);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return (Conflict("Customer receipt reference already exists."), null);
        }
    }

    private Task<List<CustomerReceipt>> ReadVoucher(int id, CancellationToken cancellationToken) =>
        WithDetails(db.CustomerReceipts.AsNoTracking().Where(x => x.Id == id || x.VoucherId == id))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
    private static CustomerReceiptVoucherResponse MapVoucher(List<CustomerReceipt> rows) =>
        new(rows[0].Id, rows.Select(Map).ToList());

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
