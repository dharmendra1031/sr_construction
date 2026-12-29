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
[Route("api/customer-ledger")]
public sealed class CustomerLedgerController(ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    // A direct entry changes the customer's net balance and the selected money
    // account once. It never creates or allocates an RA bill.
    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public async Task<ActionResult<CustomerCashEntryResponse>> Post(
        CustomerCashEntryRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty || request.EntryDate == default ||
            request.Direction is not ("In" or "Out") || request.Amount != decimal.Round(request.Amount, 2))
            return BadRequest("Choose Cash In or Cash Out, date and a valid two-decimal amount.");
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();
        var reference = request.Reference?.Trim() ?? "";
        var notes = request.Notes?.Trim() ?? "";

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (request.ProjectId is int projectId)
            await posting.LockAsync($"SRProjectFinancial:{projectId}", cancellationToken);
        await posting.LockAsync($"SRCustomerCashRequest:{request.RequestId}", cancellationToken);
        var prior = await db.CustomerCashEntries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.RequestId == request.RequestId, cancellationToken);
        if (prior is not null)
        {
            if (prior.CustomerId != request.CustomerId || prior.ProjectId != request.ProjectId || prior.MoneyAccountId != request.MoneyAccountId ||
                prior.Direction != request.Direction || prior.Amount != request.Amount ||
                prior.EntryDate != request.EntryDate || prior.Reference != reference || prior.Notes != notes)
                return Conflict("Cash entry request was already used with different details.");
            await transaction.CommitAsync(cancellationToken);
            return Ok(Map(prior));
        }
        await posting.LockAsync($"SRMoney:{request.MoneyAccountId}", cancellationToken);
        if (!await db.Customers.AnyAsync(x => x.Id == request.CustomerId, cancellationToken))
            return BadRequest("Customer does not exist.");
        if (request.ProjectId is int selectedProject && !await db.Projects.AnyAsync(x =>
            x.Id == selectedProject && x.CustomerId == request.CustomerId && x.FinanciallyClosedUtc == null, cancellationToken))
            return Conflict("Select an open project belonging to this customer.");
        var account = await db.MoneyAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.MoneyAccountId, cancellationToken);
        if (account is null) return BadRequest("Select a Cash/Bank account.");
        if (!account.IsActive || request.EntryDate < account.OpeningDate)
            return Conflict("Account is inactive or entry date precedes account opening.");
        if (request.Direction == "Out")
        {
            var balance = await MoneyAccountBalance.ReadAsync(db, [account], cancellationToken);
            if (request.Amount > balance[account.Id])
                return Conflict("Insufficient available cash/bank balance.");
        }
        var entry = new CustomerCashEntry
        {
            CustomerId = request.CustomerId, ProjectId = request.ProjectId, MoneyAccountId = account.Id,
            Direction = request.Direction, Amount = request.Amount, EntryDate = request.EntryDate,
            Reference = reference, Notes = notes, RequestId = request.RequestId,
            PostedByUserId = userId.Value
        };
        db.CustomerCashEntries.Add(entry);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Cash entry request was already posted.");
        }
        return CreatedAtAction(nameof(List), new { customerId = entry.CustomerId }, Map(entry));
    }

    private static CustomerCashEntryResponse Map(CustomerCashEntry entry) =>
        new(entry.Id, entry.CustomerId, entry.MoneyAccountId, entry.Direction, entry.Amount,
            entry.EntryDate, entry.Reference, entry.Notes, entry.ProjectId);

    [HttpGet]
    public async Task<ActionResult<PagedResult<CustomerLedgerEntryResponse>>> List(
        [FromQuery] int customerId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (customerId <= 0 || page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Customer ID and valid pagination are required.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var customer = await db.Customers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == customerId, cancellationToken);
        if (customer is null)
            return NotFound("Customer does not exist.");

        // Derived from issued bills, credit notes and actual customer money movements.
        // This is a pre-tax customer billing statement, not a statutory general ledger.
        var issues = await db.RaBillIssues.AsNoTracking()
            .Where(x => x.CustomerId == customerId)
            .Include(x => x.RaBill).ThenInclude(x => x.Project)
            .ToListAsync(cancellationToken);
        var credits = await db.SalesCreditNotes.AsNoTracking()
            .Where(x => x.Issue.CustomerId == customerId)
            .Include(x => x.Issue).ThenInclude(x => x.RaBill)
                .ThenInclude(x => x.Project)
            .ToListAsync(cancellationToken);

        var receipts = await db.CustomerReceipts.AsNoTracking()
            .Where(x => x.Issue.CustomerId == customerId)
            .Include(x => x.Issue).ThenInclude(x => x.RaBill)
                .ThenInclude(x => x.Project)
            .Include(x => x.Reversal)
            .ToListAsync(cancellationToken);

        var cashEntries = await db.CustomerCashEntries.AsNoTracking()
            .Where(x => x.CustomerId == customerId).Include(x => x.Account).Include(x => x.Project).ToListAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        var entries = issues.Select(x => new Entry(
                x.Id, "RA Bill", x.RaBillId, x.RaBill.BillNumber,
                x.RaBill.ProjectId, x.RaBill.Project.Name,
                x.RaBill.BillNumber, x.RaBill.BillDate, x.IssuedUtc,
                "Issued measured work (pre-tax)", x.Amount, 0m))
            .Concat(credits.Select(x => new Entry(
                x.Id, "Credit Note", x.Issue.RaBillId, x.Issue.RaBill.BillNumber,
                x.Issue.RaBill.ProjectId, x.Issue.RaBill.Project.Name,
                x.CreditNumber, x.CreditDate, x.PostedUtc,
                x.Reason, 0m, x.Amount)))
            .Concat(receipts.Select(x => new Entry(
                x.Id, "Customer Receipt", x.Issue.RaBillId,
                x.Issue.RaBill.BillNumber,
                x.Issue.RaBill.ProjectId, x.Issue.RaBill.Project.Name,
                x.Reference, x.ReceiptDate, x.PostedUtc,
                "Received into money account #" + x.MoneyAccountId,
                0m, x.Amount, x.Amount, 0m)))
            .Concat(receipts.Where(x => x.Reversal is not null)
                .Select(x => new Entry(
                    x.Reversal!.Id, "Receipt Reversal", x.Issue.RaBillId,
                    x.Issue.RaBill.BillNumber,
                    x.Issue.RaBill.ProjectId, x.Issue.RaBill.Project.Name,
                    x.Reference, x.Reversal.ReversalDate, x.Reversal.PostedUtc,
                    x.Reversal.Reason, x.Amount, 0m, 0m, x.Amount)))
            .Concat(cashEntries.Select(x => new Entry(
                x.Id, x.Direction == "In" ? "Cash In" : "Cash Out", null, null, x.ProjectId, x.Project?.Name,
                $"CC-{x.Id:D6}", x.EntryDate, x.PostedUtc,
                "Cash " + x.Direction + " · " + x.Account.Name +
                (string.IsNullOrWhiteSpace(x.Reference) ? "" : " · " + x.Reference) +
                (string.IsNullOrWhiteSpace(x.Notes) ? "" : " · " + x.Notes),
                x.Direction == "Out" ? x.Amount : 0m, x.Direction == "In" ? x.Amount : 0m,
                x.Direction == "In" ? x.Amount : 0m, x.Direction == "Out" ? x.Amount : 0m)))
            .OrderBy(x => x.PostedUtc)
            .ThenBy(x => x.Type)
            .ThenBy(x => x.Id)
            .ToList();

        decimal balance = 0;
        var result = new List<CustomerLedgerEntryResponse>(entries.Count);
        foreach (var entry in entries)
        {
            balance += entry.Debit - entry.Credit;
            result.Add(new CustomerLedgerEntryResponse(
                entry.Id, entry.Type, customer.Id, customer.Name,
                entry.RaBillId, entry.RaBillNumber,
                entry.ProjectId, entry.ProjectName,
                entry.Number, entry.Date, entry.PostedUtc,
                entry.Description, entry.Debit, entry.Credit, balance, entry.CashIn, entry.CashOut));
        }

        return Ok(new PagedResult<CustomerLedgerEntryResponse>(
            result.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            result.Count, page, pageSize));
    }

    private sealed record Entry(int Id, string Type,
        int? RaBillId, string? RaBillNumber,
        int? ProjectId, string? ProjectName,
        string Number, DateOnly Date, DateTime PostedUtc,
        string Description, decimal Debit, decimal Credit, decimal CashIn = 0m, decimal CashOut = 0m);
}
