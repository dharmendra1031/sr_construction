using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/supplier-ledger")]
public sealed class SupplierLedgerController(ConstructionDbContext db) : ControllerBase
{
    // Keep historical records readable and reject stale clients attempting new entries.
    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public IActionResult Post() =>
        StatusCode(StatusCodes.Status410Gone, "Supplier payments must be recorded against purchase invoices.");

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
                incoming ? "Previous cash receipt" : "Previous cash payment", $"SC-{entry.Id:D6}", entry.EntryDate, entry.PostedUtc,
                "Historical supplier entry · " + entry.Account.Name +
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
