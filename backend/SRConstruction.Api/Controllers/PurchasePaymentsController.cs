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
    ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet("purchase-payments")]
    public async Task<ActionResult<PagedResult<PurchasePaymentResponse>>> List(
        [FromQuery] int? purchaseInvoiceId, [FromQuery] string? search,
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || purchaseInvoiceId is <= 0 ||
            (status is not null && status is not ("Unallocated" or "Funded" or "Reversed")))
            return BadRequest("Invalid filter or pagination.");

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

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost("purchase-payments")]
    public async Task<ActionResult<PurchasePaymentResponse>> Record(
        PurchasePaymentRequest request, CancellationToken cancellationToken)
    {
        if (request.PaymentDate == default ||
            string.IsNullOrWhiteSpace(request.Reference) ||
            request.Amount != decimal.Round(request.Amount, 2))
            return BadRequest("Payment date, reference and two-decimal amount are required.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await stock.LockInvoiceAsync(request.PurchaseInvoiceId, cancellationToken);

        var invoice = await db.PurchaseInvoices
            .Include(x => x.Receipt)
            .Include(x => x.Lines).ThenInclude(x => x.Returns)
            .Include(x => x.Payments).ThenInclude(x => x.Reversal)
            .Include(x => x.Supplier)
            .Include(x => x.Withholding)
            .FirstOrDefaultAsync(x => x.Id == request.PurchaseInvoiceId,
                cancellationToken);
        if (invoice is null)
            return BadRequest("Purchase invoice does not exist.");
        if (invoice.Receipt is null)
            return Conflict("Receive the material before recording payment.");

        var total = invoice.Lines.Sum(x => decimal.Round(
            x.Quantity * x.UnitPrice, 2, MidpointRounding.AwayFromZero));
        var returned = invoice.Lines.Sum(x => x.Returns.Sum(r => r.Amount));
        var remaining = total - returned -
            invoice.Payments.Where(x => x.Reversal == null).Sum(x => x.Amount) -
            (invoice.Withholding?.Amount ?? 0m);
        if (request.Amount > remaining)
            return Conflict("Payment exceeds outstanding supplier amount.");

        var reference = request.Reference.Trim().ToUpperInvariant();
        if (invoice.Payments.Any(x => x.Reference == reference))
            return Conflict("Payment reference already recorded for this invoice.");

        var payment = new PurchasePayment
        {
            PurchaseInvoiceId = invoice.Id,
            Amount = request.Amount,
            PaymentDate = request.PaymentDate,
            Method = request.Method,
            Reference = reference,
            Notes = request.Notes?.Trim() ?? "",
            RecordedUtc = DateTime.UtcNow,
            RecordedByUserId = userId.Value
        };
        db.PurchasePayments.Add(payment);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Payment reference already recorded for this invoice.");
        }

        payment.Invoice = invoice;
        return CreatedAtAction(nameof(Get), new { id = payment.Id }, Map(payment));
    }

    [HttpGet("supplier-outstanding")]
    public async Task<ActionResult<PagedResult<SupplierOutstandingResponse>>> Outstanding(
        [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Invalid pagination.");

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
            return new SupplierOutstandingResponse(
                supplier.Id, supplier.Code, supplier.Name,
                billed - (amount?.Returned ?? 0), paid,
                billed - (amount?.Returned ?? 0) - paid - tds, tds);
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
