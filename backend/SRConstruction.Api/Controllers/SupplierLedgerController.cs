using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/supplier-ledger")]
public sealed class SupplierLedgerController(ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    // A direct entry changes the supplier's net balance and the selected money
    // account once. It never creates or allocates a purchase invoice.
    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public async Task<ActionResult<SupplierCashEntryResponse>> Post(
        SupplierCashEntryRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty || request.EntryDate == default ||
            request.Direction is not ("In" or "Out") || request.Amount != decimal.Round(request.Amount, 2))
            return BadRequest("Choose Cash In or Cash Out, date and a valid two-decimal amount.");
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();
        var reference = request.Reference?.Trim() ?? "";
        var notes = request.Notes?.Trim() ?? "";

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRSupplierCashRequest:{request.RequestId}", cancellationToken);
        var prior = await db.SupplierCashEntries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.RequestId == request.RequestId, cancellationToken);
        if (prior is not null)
        {
            if (prior.SupplierId != request.SupplierId || prior.MoneyAccountId != request.MoneyAccountId ||
                prior.Direction != request.Direction || prior.Amount != request.Amount ||
                prior.EntryDate != request.EntryDate || prior.Reference != reference || prior.Notes != notes)
                return Conflict("Cash entry request was already used with different details.");
            await transaction.CommitAsync(cancellationToken);
            return Ok(Map(prior));
        }
        await posting.LockAsync($"SRMoney:{request.MoneyAccountId}", cancellationToken);
        if (!await db.Suppliers.AnyAsync(x => x.Id == request.SupplierId, cancellationToken))
            return BadRequest("Supplier does not exist.");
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
        var entry = new SupplierCashEntry
        {
            SupplierId = request.SupplierId, MoneyAccountId = account.Id,
            Direction = request.Direction, Amount = request.Amount, EntryDate = request.EntryDate,
            Reference = reference, Notes = notes, RequestId = request.RequestId,
            PostedByUserId = userId.Value
        };
        db.SupplierCashEntries.Add(entry);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Cash entry request was already posted.");
        }
        return CreatedAtAction(nameof(List), new { supplierId = entry.SupplierId }, Map(entry));
    }

    private static SupplierCashEntryResponse Map(SupplierCashEntry entry) =>
        new(entry.Id, entry.SupplierId, entry.MoneyAccountId, entry.Direction, entry.Amount,
            entry.EntryDate, entry.Reference, entry.Notes);

    [HttpGet]
    public async Task<ActionResult<PagedResult<SupplierLedgerEntryResponse>>> List(
        [FromQuery] int supplierId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (supplierId <= 0 || page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Supplier ID and valid pagination are required.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var supplier = await db.Suppliers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == supplierId, cancellationToken);
        if (supplier is null)
            return NotFound("Supplier does not exist.");

        var invoices = await db.PurchaseInvoices.AsNoTracking()
            .Where(x => x.SupplierId == supplierId && x.Receipt != null)
            .Include(x => x.Receipt)
            .Include(x => x.Lines).ThenInclude(x => x.Returns)
            .Include(x => x.Payments).ThenInclude(x => x.Reversal)
            .Include(x => x.Payments).ThenInclude(x => x.Allocation)
            .Include(x => x.Withholding)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var cash = await db.SupplierCashEntries.AsNoTracking()
            .Where(x => x.SupplierId == supplierId).Include(x => x.Account).ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var entries = new List<Entry>();
        foreach (var invoice in invoices)
        {
            var amount = invoice.Lines.Sum(line =>
                decimal.Round(line.Quantity * line.UnitPrice, 2,
                    MidpointRounding.AwayFromZero));
            entries.Add(new Entry($"Invoice-{invoice.Id}", invoice.Id,
                invoice.InvoiceNumber, "Purchase Invoice", invoice.InvoiceNumber,
                invoice.InvoiceDate, invoice.Receipt!.ReceivedUtc,
                "Materials received", 0m, amount));

            foreach (var voucher in invoice.Lines.SelectMany(x => x.Returns).GroupBy(x => x.VoucherId ?? x.Id))
            {
                var returned = voucher.OrderBy(x => x.Id).First();
                entries.Add(new Entry($"Return-{voucher.Key}", invoice.Id,
                    invoice.InvoiceNumber, "Purchase Return",
                    $"RET-{voucher.Key:D6}", DateOnly.FromDateTime(returned.PostedUtc),
                    returned.PostedUtc, "Returned supplier material",
                    voucher.Sum(x => x.Amount), 0m));
            }

            if (invoice.Withholding is { } withholding)
                entries.Add(new Entry($"TDS-{withholding.Id}", invoice.Id,
                    invoice.InvoiceNumber, "Supplier TDS Withholding",
                    withholding.Reference, withholding.DeductionDate,
                    withholding.PostedUtc,
                    $"Withheld; government deposit pending ({withholding.Section})",
                    withholding.Amount, 0m));

            foreach (var payment in invoice.Payments)
            {
                entries.Add(new Entry($"Payment-{payment.Id}", invoice.Id,
                    invoice.InvoiceNumber, "Supplier Payment",
                    payment.Reference, payment.PaymentDate, payment.RecordedUtc,
                    payment.Allocation is null ? "Recorded supplier payment (account pending)" : "Supplier payment funded from Cash/Bank",
                    payment.Amount, 0m, CashOut: payment.Allocation is null ? 0m : payment.Amount));

                if (payment.Reversal is not null)
                    entries.Add(new Entry($"PaymentReversal-{payment.Reversal.Id}",
                        invoice.Id, invoice.InvoiceNumber, "Supplier Payment Reversal",
                        payment.Reference, payment.Reversal.ReversalDate,
                        payment.Reversal.PostedUtc, payment.Reversal.Reason,
                        0m, payment.Amount, CashIn: payment.Allocation is null ? 0m : payment.Amount));
            }
        }

        foreach (var entry in cash)
        {
            var incoming = entry.Direction == "In";
            entries.Add(new Entry($"SupplierCash-{entry.Id}", null, null,
                incoming ? "Cash In" : "Cash Out", $"SC-{entry.Id:D6}", entry.EntryDate, entry.PostedUtc,
                "Direct supplier cash · " + entry.Account.Name +
                (string.IsNullOrWhiteSpace(entry.Reference) ? "" : " · " + entry.Reference) +
                (string.IsNullOrWhiteSpace(entry.Notes) ? "" : " · " + entry.Notes),
                incoming ? 0m : entry.Amount, incoming ? entry.Amount : 0m,
                incoming ? entry.Amount : 0m, incoming ? 0m : entry.Amount));
        }
        decimal balance = 0m;
        var results = new List<SupplierLedgerEntryResponse>(entries.Count);
        foreach (var entry in entries.OrderBy(x => x.PostedUtc)
                     .ThenBy(x => x.Id))
        {
            balance += entry.Credit - entry.Debit;
            results.Add(new SupplierLedgerEntryResponse(entry.Id,
                supplier.Id, supplier.Name, entry.InvoiceId, entry.InvoiceNumber,
                entry.Type, entry.Number, entry.Date, entry.PostedUtc,
                entry.Description, entry.Debit, entry.Credit, balance, entry.CashIn, entry.CashOut));
        }

        return Ok(new PagedResult<SupplierLedgerEntryResponse>(
            results.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            results.Count, page, pageSize));
    }

    private sealed record Entry(string Id, int? InvoiceId, string? InvoiceNumber,
        string Type, string Number, DateOnly Date, DateTime PostedUtc,
        string Description, decimal Debit, decimal Credit, decimal CashIn = 0m, decimal CashOut = 0m);
}
