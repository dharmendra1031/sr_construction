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
[Route("api/invoice-tax-adjustments")]
public sealed class InvoiceTaxAdjustmentsController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<InvoiceTaxAdjustmentResponse>>> List(
        [FromQuery] int? taxPostingId, [FromQuery] string? sourceType,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (taxPostingId is <= 0 || sourceType is not null &&
            sourceType is not ("PurchaseReturn" or "SalesCreditNote") ||
            page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Invalid tax adjustment filters.");

        var query = db.InvoiceTaxAdjustments.AsNoTracking();
        if (taxPostingId.HasValue)
            query = query.Where(x => x.InvoiceTaxPostingId == taxPostingId.Value);
        if (sourceType is not null)
            query = query.Where(x => x.SourceType == sourceType);

        var total = await query.CountAsync(cancellationToken);
        var items = await query.Include(x => x.Lines)
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<InvoiceTaxAdjustmentResponse>(
            items.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<InvoiceTaxAdjustmentResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var item = await db.InvoiceTaxAdjustments.AsNoTracking()
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return item is null ? NotFound() : Ok(Map(item));
    }

    [HttpGet("summary")]
    public async Task<ActionResult<TaxAdjustmentRegisterSummary>> Summary(
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
        CancellationToken cancellationToken = default)
    {
        if (fromDate > toDate) return BadRequest("Invalid date range.");
        var query = db.InvoiceTaxAdjustments.AsNoTracking().AsQueryable();
        if (fromDate.HasValue)
            query = query.Where(x => x.AdjustmentDate >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(x => x.AdjustmentDate <= toDate.Value);
        var rows = await query.Select(x => new
        {
            x.SourceType, x.TaxableAmount, x.Cgst, x.Sgst, x.Igst
        }).ToListAsync(cancellationToken);
        var purchase = rows.Where(x => x.SourceType == "PurchaseReturn").ToList();
        var sales = rows.Where(x => x.SourceType == "SalesCreditNote").ToList();
        return Ok(new TaxAdjustmentRegisterSummary(
            purchase.Sum(x => x.TaxableAmount),
            purchase.Sum(x => x.Cgst), purchase.Sum(x => x.Sgst),
            purchase.Sum(x => x.Igst), sales.Sum(x => x.TaxableAmount),
            sales.Sum(x => x.Cgst), sales.Sum(x => x.Sgst),
            sales.Sum(x => x.Igst)));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost]
    public async Task<ActionResult<InvoiceTaxAdjustmentResponse>> Post(
        InvoiceTaxAdjustmentRequest request, CancellationToken cancellationToken)
    {
        if (!request.ComplianceConfirmed)
            return BadRequest("Verify source credit-note evidence and tax adjustments.");
        if (request.SourceType is not ("PurchaseReturn" or "SalesCreditNote") ||
            request.SourceId <= 0)
            return BadRequest("Select a valid return or credit note.");
        if (request.SourceType == "SalesCreditNote" && !request.RecipientItcChecked)
            return BadRequest("Confirm recipient ITC not claimed or reversed before recording output GST adjustment.");
        if (request.SourceType == "PurchaseReturn" &&
            (request.Lines.Count != 0 ||
             string.IsNullOrWhiteSpace(request.SupplierCreditNoteNumber) ||
             request.SupplierCreditNoteNumber.Trim().Length > 60))
            return BadRequest("Supplier credit-note reference is required for returned goods.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();

        // Resolve and lock the original tax document; prior adjustments must be read
        // inside the same serializable transaction as the new immutable posting.
        var documentId = request.SourceType == "PurchaseReturn"
            ? await db.PurchaseReturns.AsNoTracking()
                .Where(x => x.Id == request.SourceId)
                .Select(x => (int?)x.Line.PurchaseInvoiceId)
                .FirstOrDefaultAsync(cancellationToken)
            : await db.SalesCreditNotes.AsNoTracking()
                .Where(x => x.Id == request.SourceId)
                .Select(x => (int?)x.Issue.RaBillId)
                .FirstOrDefaultAsync(cancellationToken);
        if (documentId is null) return NotFound("Source return/credit note not found.");
        var kind = request.SourceType == "PurchaseReturn" ? "Purchase" : "RaBill";

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRTax:{kind}:{documentId}", cancellationToken);
        if (kind == "Purchase"
            ? await ProjectFinancialLock.AnyPurchaseClosedAsync(db, [documentId.Value], cancellationToken)
            : await ProjectFinancialLock.AnyBillClosedAsync(db, [documentId.Value], cancellationToken))
            return Conflict(ProjectFinancialLock.Message);
        if (await db.InvoiceTaxAdjustments.AsNoTracking()
            .AnyAsync(x => x.SourceType == request.SourceType &&
                x.SourceId == request.SourceId, cancellationToken))
            return Conflict("This return or credit note already has a GST adjustment.");

        var tax = await db.InvoiceTaxPostings.AsNoTracking()
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.DocumentType == kind &&
                x.DocumentId == documentId, cancellationToken);
        if (tax is null)
            return Conflict("Post the original invoice tax snapshot before its GST adjustment.");

        DateOnly date;
        string number;
        string reason;
        List<InvoiceTaxAdjustmentLineRequest> splits;
        if (request.SourceType == "PurchaseReturn")
        {
            var returned = await db.PurchaseReturns.AsNoTracking()
                .FirstAsync(x => x.Id == request.SourceId, cancellationToken);
            date = DateOnly.FromDateTime(returned.PostedUtc);
            number = request.SupplierCreditNoteNumber.Trim().ToUpperInvariant();
            reason = returned.Reason;
            splits = [new InvoiceTaxAdjustmentLineRequest
            {
                SourceLineId = returned.PurchaseInvoiceLineId,
                TaxableAmount = returned.Amount
            }];
        }
        else
        {
            var credit = await db.SalesCreditNotes.AsNoTracking()
                .FirstAsync(x => x.Id == request.SourceId, cancellationToken);
            date = credit.CreditDate;
            number = credit.CreditNumber;
            reason = credit.Reason;
            splits = request.Lines;
            if (splits is not { Count: >= 1 and <= 50 } ||
                splits.Select(x => x.SourceLineId).Distinct().Count() != splits.Count ||
                splits.Any(x => x.SourceLineId <= 0 || x.TaxableAmount <= 0 ||
                    x.TaxableAmount != decimal.Round(x.TaxableAmount, 2)) ||
                splits.Sum(x => x.TaxableAmount) != credit.Amount)
                return BadRequest("Allocate the exact pre-tax credit amount across original invoice lines.");
        }
        if (date < tax.InvoiceDate)
            return Conflict("Credit/return date cannot precede the original tax invoice.");

        var prior = await db.InvoiceTaxAdjustmentLines.AsNoTracking()
            .Where(x => x.Adjustment.InvoiceTaxPostingId == tax.Id)
            .ToListAsync(cancellationToken);
        var taxLines = tax.Lines.ToDictionary(x => x.SourceLineId);
        var lines = new List<InvoiceTaxAdjustmentLine>();
        foreach (var split in splits)
        {
            if (!taxLines.TryGetValue(split.SourceLineId, out var original))
                return BadRequest("Credit allocation references a different invoice line.");

            var previous = prior.Where(x => x.SourceLineId == split.SourceLineId).ToList();
            var remainingBase = original.TaxableAmount - previous.Sum(x => x.TaxableAmount);
            if (split.TaxableAmount <= 0 || split.TaxableAmount > remainingBase ||
                split.TaxableAmount != decimal.Round(split.TaxableAmount, 2))
                return Conflict("GST adjustment exceeds the unadjusted invoice line base.");

            var remainingCgst = original.Cgst - previous.Sum(x => x.Cgst);
            var remainingSgst = original.Sgst - previous.Sum(x => x.Sgst);
            var remainingIgst = original.Igst - previous.Sum(x => x.Igst);
            var calculated = InvoiceTaxCalculator.CalculateLine(original.SourceLineId,
                original.HsnSac, split.TaxableAmount, original.GstRate, tax.TaxMode);
            var finalLine = split.TaxableAmount == remainingBase;
            lines.Add(new InvoiceTaxAdjustmentLine
            {
                SourceLineId = split.SourceLineId,
                TaxableAmount = split.TaxableAmount,
                Cgst = finalLine ? remainingCgst : Math.Min(remainingCgst, calculated.Cgst),
                Sgst = finalLine ? remainingSgst : Math.Min(remainingSgst, calculated.Sgst),
                Igst = finalLine ? remainingIgst : Math.Min(remainingIgst, calculated.Igst)
            });
        }

        var adjustment = new InvoiceTaxAdjustment
        {
            InvoiceTaxPostingId = tax.Id,
            SourceType = request.SourceType,
            SourceId = request.SourceId,
            SourceNumber = number,
            AdjustmentDate = date,
            Reason = reason,
            TaxableAmount = lines.Sum(x => x.TaxableAmount),
            Cgst = lines.Sum(x => x.Cgst),
            Sgst = lines.Sum(x => x.Sgst),
            Igst = lines.Sum(x => x.Igst),
            Lines = lines,
            PostedByUserId = userId.Value,
            PostedUtc = DateTime.UtcNow
        };

        db.InvoiceTaxAdjustments.Add(adjustment);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicate(ex))
        {
            return Conflict("GST adjustment already exists.");
        }

        return CreatedAtAction(nameof(Get), new { id = adjustment.Id }, Map(adjustment));
    }

    private static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 } ||
        (ex.InnerException?.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" &&
         ex.InnerException.Message.Contains("UNIQUE constraint failed", StringComparison.Ordinal));

    private static InvoiceTaxAdjustmentResponse Map(InvoiceTaxAdjustment x) =>
        new(x.Id, x.InvoiceTaxPostingId, x.SourceType, x.SourceId,
            x.SourceNumber, x.AdjustmentDate, x.Reason,
            x.TaxableAmount, x.Cgst, x.Sgst, x.Igst, x.PostedUtc,
            x.Lines.OrderBy(line => line.Id)
                .Select(line => new InvoiceTaxAdjustmentLineResponse(
                    line.SourceLineId, line.TaxableAmount,
                    line.Cgst, line.Sgst, line.Igst)).ToList());
}
