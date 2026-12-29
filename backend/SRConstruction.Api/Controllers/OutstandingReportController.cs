using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/outstanding-report")]
public sealed class OutstandingReportController(ConstructionDbContext db) : ControllerBase
{
    // Existing dashboard total: one consistent read, using the same document balances
    // as the report. Clamp at party level, not individual invoice level.
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] string? type, CancellationToken cancellationToken)
    {
        if (type is not ("Customer" or "Supplier")) return BadRequest("Select Customer or Supplier.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        decimal amount;
        if (type == "Customer")
        {
            var bills = await db.RaBillIssues.AsNoTracking().Include(x => x.CreditNotes)
                .Include(x => x.Receipts).ThenInclude(x => x.Reversal)
                .AsSplitQuery().ToListAsync(cancellationToken);
            var balances = bills.GroupBy(x => x.CustomerId)
                .ToDictionary(g => g.Key, g => g.Sum(FinancialOutstanding.Receivable));
            var direct = await db.CustomerCashEntries.AsNoTracking().GroupBy(x => x.CustomerId)
                .Select(g => new { CustomerId = g.Key,
                    NetDebit = g.Sum(x => x.Direction == "Out" ? x.Amount : -x.Amount) })
                .ToListAsync(cancellationToken);
            foreach (var entry in direct)
                balances[entry.CustomerId] = balances.GetValueOrDefault(entry.CustomerId) + entry.NetDebit;
            amount = balances.Values.Sum(balance => Math.Max(0m, balance));
        }
        else
        {
            var invoices = await db.PurchaseInvoices.AsNoTracking().Where(x => x.Receipt != null)
                .Include(x => x.Lines).ThenInclude(x => x.Returns)
                .Include(x => x.Payments).ThenInclude(x => x.Reversal)
                .Include(x => x.Withholding).AsSplitQuery().ToListAsync(cancellationToken);
            var balances = invoices.GroupBy(x => x.SupplierId)
                .ToDictionary(g => g.Key, g => g.Sum(FinancialOutstanding.Payable));
            var direct = await db.SupplierCashEntries.AsNoTracking().GroupBy(x => x.SupplierId)
                .Select(g => new { SupplierId = g.Key,
                    NetCredit = g.Sum(x => x.Direction == "In" ? x.Amount : -x.Amount) })
                .ToListAsync(cancellationToken);
            foreach (var entry in direct)
                balances[entry.SupplierId] = balances.GetValueOrDefault(entry.SupplierId) + entry.NetCredit;
            amount = balances.Values.Sum(balance => Math.Max(0m, balance));
        }
        await transaction.CommitAsync(cancellationToken);
        return Ok(new { Amount = amount });
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<OutstandingReportResponse>>> List(
        [FromQuery] string? type, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 ||
            (type is not null && type is not ("All" or "Customer" or "Supplier")))
            return BadRequest("Invalid type or pagination.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var customers = db.Customers.AsNoTracking().AsQueryable();
        var suppliers = db.Suppliers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            customers = customers.Where(x => x.Code.Contains(term) ||
                                             x.Name.Contains(term));
            suppliers = suppliers.Where(x => x.Code.Contains(term) ||
                                             x.Name.Contains(term));
        }

        var customerCount = type == "Supplier" ? 0 :
            await customers.CountAsync(cancellationToken);
        var supplierCount = type == "Customer" ? 0 :
            await suppliers.CountAsync(cancellationToken);

        var skip = (long)(page - 1) * pageSize;
        var result = new List<OutstandingReportResponse>(pageSize);

        if (skip < customerCount)
        {
            var selected = await customers.OrderBy(x => x.Id)
                .Skip((int)skip).Take(pageSize)
                .ToListAsync(cancellationToken);

            var ids = selected.Select(x => x.Id).ToArray();
            var issues = await db.RaBillIssues.AsNoTracking()
                .Where(x => ids.Contains(x.CustomerId))
                .Include(x => x.CreditNotes)
                .Include(x => x.Receipts).ThenInclude(x => x.Reversal)
                .AsSplitQuery().ToListAsync(cancellationToken);
            var grouped = issues.GroupBy(x => x.CustomerId)
                .ToDictionary(x => x.Key, x => x.ToList());

            var directCash = await db.CustomerCashEntries.AsNoTracking()
                .Where(x => ids.Contains(x.CustomerId)).GroupBy(x => x.CustomerId)
                .Select(g => new { CustomerId = g.Key,
                    CashIn = g.Sum(x => x.Direction == "In" ? x.Amount : 0m),
                    CashOut = g.Sum(x => x.Direction == "Out" ? x.Amount : 0m),
                    LastPosted = g.Max(x => x.PostedUtc) }).ToDictionaryAsync(x => x.CustomerId, cancellationToken);
            foreach (var customer in selected)
            {
                grouped.TryGetValue(customer.Id, out var bills);
                bills ??= [];
                var adjustments = bills.Sum(x => x.CreditNotes.Sum(c => c.Amount));
                var paid = bills.Sum(x => x.Receipts
                    .Where(r => r.Reversal is null).Sum(r => r.Amount));
                var billed = bills.Sum(x => x.Amount);
                var openDocuments = bills.Count(x => FinancialOutstanding.Receivable(x) > 0);
                var lastActivity = bills.SelectMany(x =>
                        new[] { x.IssuedUtc }
                            .Concat(x.CreditNotes.Select(c => c.PostedUtc))
                            .Concat(x.Receipts.Select(r => r.PostedUtc))
                            .Concat(x.Receipts.Where(r => r.Reversal is not null)
                                .Select(r => r.Reversal!.PostedUtc)))
                    .Cast<DateTime?>().Max();

                directCash.TryGetValue(customer.Id, out var direct);
                var cashIn = direct?.CashIn ?? 0m;
                var cashOut = direct?.CashOut ?? 0m;
                if (direct is not null && (!lastActivity.HasValue || direct.LastPosted > lastActivity.Value))
                    lastActivity = direct.LastPosted;

                result.Add(new OutstandingReportResponse(customer.Id,
                    customer.Code, customer.Name, "Customer",
                    openDocuments, lastActivity.HasValue
                        ? DateOnly.FromDateTime(lastActivity.Value) : null,
                    billed, adjustments, paid, billed - adjustments - paid - cashIn + cashOut,
                    DirectCashIn: cashIn, DirectCashOut: cashOut));
            }
        }

        var supplierSkip = Math.Max(0L, skip - customerCount);
        if (type != "Customer" && result.Count < pageSize &&
            supplierSkip < supplierCount)
        {
            var selected = await suppliers.OrderBy(x => x.Id)
                .Skip((int)supplierSkip).Take(pageSize - result.Count)
                .ToListAsync(cancellationToken);

            var ids = selected.Select(x => x.Id).ToArray();
            var invoices = await db.PurchaseInvoices.AsNoTracking()
                .Where(x => ids.Contains(x.SupplierId) && x.Receipt != null)
                .Include(x => x.Receipt)
                .Include(x => x.Lines).ThenInclude(x => x.Returns)
                .Include(x => x.Payments).ThenInclude(x => x.Reversal)
                .Include(x => x.Withholding)
                .AsSplitQuery().ToListAsync(cancellationToken);
            var grouped = invoices.GroupBy(x => x.SupplierId)
                .ToDictionary(x => x.Key, x => x.ToList());

            var directCash = await db.SupplierCashEntries.AsNoTracking()
                .Where(x => ids.Contains(x.SupplierId)).GroupBy(x => x.SupplierId)
                .Select(g => new { SupplierId = g.Key,
                    CashIn = g.Sum(x => x.Direction == "In" ? x.Amount : 0m),
                    CashOut = g.Sum(x => x.Direction == "Out" ? x.Amount : 0m),
                    LastPosted = g.Max(x => x.PostedUtc) }).ToDictionaryAsync(x => x.SupplierId, cancellationToken);

            foreach (var supplier in selected)
            {
                grouped.TryGetValue(supplier.Id, out var received);
                received ??= [];
                var billed = received.Sum(x => x.Lines.Sum(line =>
                    decimal.Round(line.Quantity * line.UnitPrice, 2,
                        MidpointRounding.AwayFromZero)));
                var returned = received.Sum(x => x.Lines.Sum(line =>
                    line.Returns.Sum(r => r.Amount)));
                var paid = received.Sum(x => x.Payments.Where(pay => pay.Reversal == null).Sum(pay => pay.Amount));
                var tds = received.Sum(x => x.Withholding?.Amount ?? 0m);
                var openDocuments = received.Count(x => FinancialOutstanding.Payable(x) > 0);
                var lastActivity = received.SelectMany(x =>
                        new[] { x.Receipt!.ReceivedUtc }
                            .Concat(x.Lines.SelectMany(line =>
                                line.Returns.Select(r => r.PostedUtc)))
                            .Concat(x.Withholding is null ? Enumerable.Empty<DateTime>() :
                                new[] { x.Withholding.PostedUtc })
                            .Concat(x.Payments.Select(pay => pay.RecordedUtc))
                            .Concat(x.Payments.Where(pay => pay.Reversal != null)
                                .Select(pay => pay.Reversal!.PostedUtc)))
                    .Cast<DateTime?>().Max();

                directCash.TryGetValue(supplier.Id, out var direct);
                var cashIn = direct?.CashIn ?? 0m;
                var cashOut = direct?.CashOut ?? 0m;
                if (direct is not null && (!lastActivity.HasValue || direct.LastPosted > lastActivity.Value))
                    lastActivity = direct.LastPosted;
                result.Add(new OutstandingReportResponse(supplier.Id,
                    supplier.Code, supplier.Name, "Supplier",
                    openDocuments, lastActivity.HasValue
                        ? DateOnly.FromDateTime(lastActivity.Value) : null,
                    billed, returned, paid, billed - returned - paid - tds + cashIn - cashOut, tds, cashIn, cashOut));
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return Ok(new PagedResult<OutstandingReportResponse>(
            result, customerCount + supplierCount, page, pageSize));
    }
}
