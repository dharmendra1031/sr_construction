using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/customer-ledger")]
public sealed class CustomerLedgerController(ConstructionDbContext db) : ControllerBase
{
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

        // Derived from issued bills, credit notes and allocated customer receipts.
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
                0m, x.Amount)))
            .Concat(receipts.Where(x => x.Reversal is not null)
                .Select(x => new Entry(
                    x.Reversal!.Id, "Receipt Reversal", x.Issue.RaBillId,
                    x.Issue.RaBill.BillNumber,
                    x.Issue.RaBill.ProjectId, x.Issue.RaBill.Project.Name,
                    x.Reference, x.Reversal.ReversalDate, x.Reversal.PostedUtc,
                    x.Reversal.Reason, x.Amount, 0m)))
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
                entry.Description, entry.Debit, entry.Credit, balance));
        }

        return Ok(new PagedResult<CustomerLedgerEntryResponse>(
            result.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            result.Count, page, pageSize));
    }

    private sealed record Entry(int Id, string Type,
        int RaBillId, string RaBillNumber,
        int ProjectId, string ProjectName,
        string Number, DateOnly Date, DateTime PostedUtc,
        string Description, decimal Debit, decimal Credit);
}
