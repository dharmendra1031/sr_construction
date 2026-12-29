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
[Route("api")]
public sealed class PurchasePaymentsController(
    ConstructionDbContext db, StockPostingService stock, IHostEnvironment environment) : ControllerBase
{
    [HttpGet("purchase-payments")]
    public async Task<ActionResult<PagedResult<PurchasePaymentResponse>>> List(
        [FromQuery] int? purchaseInvoiceId, [FromQuery] string? search,
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || purchaseInvoiceId is <= 0 ||
            (long)(page - 1) * pageSize > int.MaxValue ||
            (status is not null && status is not ("Unallocated" or "Funded" or "Reversed")))
            return BadRequest("Invalid filter or pagination.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var query = db.PurchasePayments.AsNoTracking();
        if (status == "Unallocated") query = query.Where(x => x.Reversal == null && x.Allocation == null);
        if (status == "Funded") query = query.Where(x => x.Reversal == null && x.Allocation != null);
        if (status == "Reversed") query = query.Where(x => x.Reversal != null);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Reference.Contains(term) || x.Invoice.InvoiceNumber.Contains(term) || x.Invoice.Supplier.Name.Contains(term));
        }
        if (purchaseInvoiceId.HasValue)
            query = query.Where(x => x.PurchaseInvoiceId == purchaseInvoiceId.Value);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Include(x => x.Invoice).ThenInclude(x => x.Supplier)
            .Include(x => x.Allocation).Include(x => x.Reversal)
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return Ok(new PagedResult<PurchasePaymentResponse>(
            items.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("purchase-payments/{id:int}")]
    public async Task<ActionResult<PurchasePaymentResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var payment = await db.PurchasePayments.AsNoTracking()
            .Include(x => x.Invoice).ThenInclude(x => x.Supplier)
            .Include(x => x.Allocation).Include(x => x.Reversal)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return payment is null ? NotFound() : Ok(Map(payment));
    }

    [HttpGet("purchase-payments/vouchers")]
    public async Task<ActionResult<PagedResult<PurchasePaymentVoucherResponse>>> ListVouchers(
        [FromQuery] int? purchaseInvoiceId, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || purchaseInvoiceId is <= 0 ||
            (long)(page - 1) * pageSize > int.MaxValue ||
            (status is not null && status is not ("Unallocated" or "Funded" or "Reversed")))
            return BadRequest("Invalid filter or pagination.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var all = db.PurchasePayments.AsNoTracking();
        var matching = all;
        if (status == "Unallocated") matching = matching.Where(x => x.Reversal == null && x.Allocation == null);
        if (status == "Funded") matching = matching.Where(x => x.Reversal == null && x.Allocation != null);
        if (status == "Reversed") matching = matching.Where(x => x.Reversal != null);
        if (purchaseInvoiceId.HasValue) matching = matching.Where(x => x.PurchaseInvoiceId == purchaseInvoiceId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            matching = matching.Where(x => x.Reference.Contains(term) || x.Invoice.InvoiceNumber.Contains(term) || x.Invoice.Supplier.Name.Contains(term));
        }
        var roots = matching.Select(x => x.VoucherId ?? x.Id).Distinct();
        var total = await roots.CountAsync(cancellationToken);
        var ids = await roots.OrderByDescending(x => x).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var rows = await Details(all.Where(x => ids.Contains(x.Id) ||
            (x.VoucherId.HasValue && ids.Contains(x.VoucherId.Value)))).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var groups = rows.ToLookup(x => x.VoucherId ?? x.Id);
        return Ok(new PagedResult<PurchasePaymentVoucherResponse>(
            ids.Select(id => MapVoucher(groups[id].ToList())).ToList(), total, page, pageSize));
    }

    [HttpGet("purchase-payments/vouchers/{id:int}")]
    public async Task<ActionResult<PurchasePaymentVoucherResponse>> GetVoucher(int id, CancellationToken cancellationToken)
    {
        var rows = await ReadVoucher(id, cancellationToken);
        return rows.Count == 0 || rows[0].Id != id || rows[0].VoucherId != null ? NotFound() : Ok(MapVoucher(rows));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost("purchase-payments")]
    public async Task<ActionResult<PurchasePaymentResponse>> Record(PurchasePaymentRequest request, CancellationToken cancellationToken)
    {
        var (error, rows) = await RecordCore(request.PaymentDate, request.Method, request.Reference, request.Notes,
            [new PurchasePaymentLineRequest { PurchaseInvoiceId = request.PurchaseInvoiceId, Amount = request.Amount }], false, request.MoneyAccountId, cancellationToken);
        if (error is not null) return error;
        return CreatedAtAction(nameof(Get), new { id = rows![0].Id }, Map(rows[0]));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost("purchase-payments/vouchers")]
    public async Task<ActionResult<PurchasePaymentVoucherResponse>> RecordVoucher(PurchasePaymentVoucherRequest request, CancellationToken cancellationToken)
    {
        var (error, rows) = await RecordCore(request.PaymentDate, request.Method, request.Reference, request.Notes,
            request.Lines, true, request.MoneyAccountId, cancellationToken);
        if (error is not null) return error;
        var voucher = MapVoucher(rows!);
        return CreatedAtAction(nameof(GetVoucher), new { id = voucher.Id }, voucher);
    }

    private async Task<(ActionResult? Error, List<PurchasePayment>? Rows)> RecordCore(
        DateOnly date, string method, string reference, string? notes, List<PurchasePaymentLineRequest> lines,
        bool voucher, int? moneyAccountId, CancellationToken cancellationToken)
    {
        if (!moneyAccountId.HasValue && !environment.IsEnvironment("Testing"))
            return (BadRequest("Select the paying Cash/Bank account."), null);
        if (date == default || moneyAccountId is <= 0 || method is not ("Cash" or "BankTransfer") || string.IsNullOrWhiteSpace(reference) ||
            reference.Length > 100 || notes?.Length > 300 || lines is null || lines.Count is < 1 or > 50 ||
            lines.Any(x => x is null || x.PurchaseInvoiceId <= 0 || x.Amount is < 0.01m or > 1000000000000m ||
                x.Amount != decimal.Round(x.Amount, 2)) || lines.Select(x => x.PurchaseInvoiceId).Distinct().Count() != lines.Count)
            return (BadRequest("Date, payment method, reference and 1–50 distinct invoice amounts are required."), null);
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return (Unauthorized(), null);
        reference = reference.Trim().ToUpperInvariant();
        var ids = lines.Select(x => x.PurchaseInvoiceId).OrderBy(x => x).ToArray();
        // Read immutable supplier IDs before entering the transaction. All writers then use the same lock order.
        var suppliers = await db.PurchaseInvoices.AsNoTracking().Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.SupplierId }).ToListAsync(cancellationToken);
        if (suppliers.Count != ids.Length) return (BadRequest("Purchase invoice does not exist."), null);
        if (suppliers.Select(x => x.SupplierId).Distinct().Count() != 1)
            return (Conflict("All invoices must belong to the same supplier."), null);
        var supplierId = suppliers[0].SupplierId;
        var projects = await ProjectFinancialLock.ReceivedPurchaseProjectIdsAsync(db, ids, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await ProjectFinancialLock.LockProjectsAsync(stock, projects, cancellationToken);
        await stock.LockAsync($"SRSupplierPaymentReference:{supplierId}:{reference}", cancellationToken);
        foreach (var id in ids) await stock.LockInvoiceAsync(id, cancellationToken);
        var invoices = await db.PurchaseInvoices.Include(x => x.Receipt).Include(x => x.Lines).ThenInclude(x => x.Returns)
            .Include(x => x.Payments).ThenInclude(x => x.Reversal).Include(x => x.Supplier)
            .Include(x => x.Withholding).AsSplitQuery().Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken);
        if (invoices.Count != ids.Length || invoices.Any(x => x.SupplierId != supplierId || x.Receipt == null))
            return (Conflict("Receive all invoices before recording payment; select only one supplier."), null);
        if (await ProjectFinancialLock.AnyPurchaseClosedAsync(db, ids, cancellationToken))
            return (Conflict(ProjectFinancialLock.Message), null);
        // A normal payment selects its account upfront. Lock after projects/invoices
        // (same order as legacy allocation), and validate before writing either side.
        MoneyAccount? payingAccount = null;
        if (moneyAccountId is int accountId)
        {
            await stock.LockAsync($"SRMoney:{accountId}", cancellationToken);
            payingAccount = await db.MoneyAccounts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == accountId, cancellationToken);
            if (payingAccount is null) return (BadRequest("Money account does not exist."), null);
            if (!payingAccount.IsActive) return (Conflict("Money account is inactive."), null);
            if (date < payingAccount.OpeningDate) return (Conflict("Payment date precedes account opening."), null);
            if (method == "Cash" && payingAccount.Type != MoneyAccountType.Cash ||
                method == "BankTransfer" && payingAccount.Type != MoneyAccountType.Bank)
                return (Conflict("Payment method does not match the account type."), null);
            var balances = await MoneyAccountBalance.ReadAsync(db, [payingAccount], cancellationToken);
            if (lines.Sum(x => x.Amount) > balances[accountId])
                return (Conflict("Insufficient available cash/bank balance."), null);
        }
        // Preserve historical invoice-local references for old single payments, but never reuse a grouped reference.
        var referenceExists = await db.PurchasePayments.AnyAsync(x => x.Invoice.SupplierId == supplierId &&
            x.Reference == reference && (voucher || x.VoucherId != null || ids.Contains(x.PurchaseInvoiceId)), cancellationToken);
        if (referenceExists) return (Conflict("Payment reference already recorded."), null);
        var rows = new List<PurchasePayment>();
        var now = DateTime.UtcNow;
        foreach (var line in lines)
        {
            var invoice = invoices.Single(x => x.Id == line.PurchaseInvoiceId);
            var total = invoice.Lines.Sum(x => decimal.Round(x.Quantity * x.UnitPrice, 2, MidpointRounding.AwayFromZero));
            var returned = invoice.Lines.Sum(x => x.Returns.Sum(r => r.Amount));
            var remaining = total - returned - invoice.Payments.Where(x => x.Reversal == null).Sum(x => x.Amount) -
                (invoice.Withholding?.Amount ?? 0m);
            if (line.Amount > remaining) return (Conflict("Payment exceeds outstanding supplier amount."), null);
            rows.Add(new PurchasePayment { PurchaseInvoiceId = invoice.Id, Amount = line.Amount, PaymentDate = date,
                Method = method, Reference = reference, Notes = notes?.Trim() ?? "", RecordedUtc = now, RecordedByUserId = userId.Value });
        }
        try
        {
            db.PurchasePayments.Add(rows[0]);
            await db.SaveChangesAsync(cancellationToken);
            foreach (var row in rows.Skip(1)) { row.VoucherId = rows[0].Id; db.PurchasePayments.Add(row); }
            await db.SaveChangesAsync(cancellationToken);
            if (payingAccount is not null)
            {
                db.SupplierPaymentAllocations.AddRange(rows.Select(payment => new SupplierPaymentAllocation
                {
                    PurchasePaymentId = payment.Id, MoneyAccountId = payingAccount.Id,
                    AllocatedUtc = now, AllocatedByUserId = userId.Value
                }));
                await db.SaveChangesAsync(cancellationToken);
            }
            var saved = await ReadVoucher(rows[0].Id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (null, saved);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return (Conflict("Payment reference already recorded."), null);
        }
    }

    private static IQueryable<PurchasePayment> Details(IQueryable<PurchasePayment> query) =>
        query.Include(x => x.Invoice).ThenInclude(x => x.Supplier).Include(x => x.Allocation).Include(x => x.Reversal);
    private Task<List<PurchasePayment>> ReadVoucher(int id, CancellationToken cancellationToken) =>
        Details(db.PurchasePayments.AsNoTracking().Where(x => x.Id == id || x.VoucherId == id))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
    private static PurchasePaymentVoucherResponse MapVoucher(List<PurchasePayment> rows) =>
        new(rows[0].Id, rows.Select(Map).ToList());

    [HttpGet("supplier-outstanding")]
    public async Task<ActionResult<PagedResult<SupplierOutstandingResponse>>> Outstanding(
        [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid pagination.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var query = db.Suppliers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Name.Contains(term) || x.Code.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var suppliers = await query.OrderBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        var ids = suppliers.Select(x => x.Id).ToArray();
        var invoices = await db.PurchaseInvoices.AsNoTracking()
            .Where(x => ids.Contains(x.SupplierId) && x.Receipt != null)
            .Include(x => x.Lines).ThenInclude(x => x.Returns)
            .Include(x => x.Payments).ThenInclude(x => x.Reversal)
            .Include(x => x.Withholding)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var direct = await db.SupplierCashEntries.AsNoTracking().Where(x => ids.Contains(x.SupplierId))
            .GroupBy(x => x.SupplierId).Select(g => new { SupplierId = g.Key,
                CashIn = g.Sum(x => x.Direction == "In" ? x.Amount : 0m),
                CashOut = g.Sum(x => x.Direction == "Out" ? x.Amount : 0m) })
            .ToDictionaryAsync(x => x.SupplierId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var totals = invoices.GroupBy(x => x.SupplierId)
            .ToDictionary(x => x.Key, x => new
            {
                Invoiced = x.Sum(inv => inv.Lines.Sum(line =>
                    decimal.Round(line.Quantity * line.UnitPrice, 2,
                        MidpointRounding.AwayFromZero))),
                Returned = x.Sum(inv => inv.Lines.Sum(line =>
                    line.Returns.Sum(ret => ret.Amount))),
                Paid = x.Sum(inv => inv.Payments.Where(pay => pay.Reversal == null).Sum(pay => pay.Amount)),
                WithheldTds = x.Sum(inv => inv.Withholding == null ? 0m : inv.Withholding.Amount)
            });
        var rows = suppliers.Select(supplier =>
        {
            totals.TryGetValue(supplier.Id, out var amount);
            var billed = amount?.Invoiced ?? 0;
            var paid = amount?.Paid ?? 0;
            var tds = amount?.WithheldTds ?? 0;
            direct.TryGetValue(supplier.Id, out var cash);
            var cashIn = cash?.CashIn ?? 0m;
            var cashOut = cash?.CashOut ?? 0m;
            return new SupplierOutstandingResponse(
                supplier.Id, supplier.Code, supplier.Name,
                billed - (amount?.Returned ?? 0), paid,
                billed - (amount?.Returned ?? 0) - paid - tds + cashIn - cashOut, tds, cashIn, cashOut);
        }).ToList();

        return Ok(new PagedResult<SupplierOutstandingResponse>(
            rows, total, page, pageSize));
    }

    private static PurchasePaymentResponse Map(PurchasePayment payment) =>
        new(payment.Id, payment.PurchaseInvoiceId,
            payment.Invoice.SupplierId, payment.Invoice.Supplier.Name,
            payment.Invoice.InvoiceNumber,
            payment.Amount, payment.PaymentDate, payment.Method,
            payment.Reference, payment.Notes, payment.RecordedUtc,
            payment.Allocation?.MoneyAccountId,
            payment.Reversal is not null, payment.Reversal?.ReversalDate,
            payment.Reversal?.Reason);
}
