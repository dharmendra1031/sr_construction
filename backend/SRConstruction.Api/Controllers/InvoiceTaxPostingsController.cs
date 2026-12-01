using System.Data;
using System.Text.RegularExpressions;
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
[Route("api/invoice-tax-postings")]
public sealed class InvoiceTaxPostingsController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<TaxRegisterRowResponse>>> List(
        [FromQuery] string? documentType, [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var query = Filter(documentType, fromDate, toDate);
        if (query is null || page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Invalid tax register filters.");

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.InvoiceDate)
            .ThenByDescending(x => x.Id).Skip((page - 1) * pageSize)
            .Take(pageSize).Select(x => MapRow(x))
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<TaxRegisterRowResponse>(rows, total, page, pageSize));
    }

    [HttpGet("summary")]
    public async Task<ActionResult<TaxRegisterTotalsResponse>> Summary(
        [FromQuery] string? documentType, [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate, CancellationToken cancellationToken = default)
    {
        var query = Filter(documentType, fromDate, toDate);
        if (query is null)
            return BadRequest("Invalid tax register filters.");

        var rows = await query.Select(x => new
        {
            x.TaxableAmount, x.Cgst, x.Sgst, x.Igst, x.GstTotal,
            x.InvoiceTotal, x.EstimatedTds, x.DocumentType
        }).ToListAsync(cancellationToken);
        return Ok(new TaxRegisterTotalsResponse(rows.Count,
            rows.Sum(x => x.TaxableAmount), rows.Sum(x => x.Cgst),
            rows.Sum(x => x.Sgst), rows.Sum(x => x.Igst),
            rows.Sum(x => x.GstTotal), rows.Sum(x => x.InvoiceTotal),
            rows.Sum(x => x.EstimatedTds),
            rows.Where(x => x.DocumentType == "Purchase").Sum(x => x.GstTotal),
            rows.Where(x => x.DocumentType == "RaBill").Sum(x => x.GstTotal)));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<InvoiceTaxPostingResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var tax = await db.InvoiceTaxPostings.AsNoTracking()
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return tax is null ? NotFound() : Ok(Map(tax));
    }

    [HttpGet("document/{documentType}/{documentId:int}")]
    public async Task<ActionResult<InvoiceTaxPostingResponse>> GetDocument(
        string documentType, int documentId, CancellationToken cancellationToken)
    {
        var tax = await db.InvoiceTaxPostings.AsNoTracking()
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.DocumentType == documentType &&
                x.DocumentId == documentId, cancellationToken);
        return tax is null ? NotFound() : Ok(Map(tax));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost("preview")]
    public async Task<ActionResult<InvoiceTaxPostingResponse>> Preview(
        InvoiceTaxPostingRequest request, CancellationToken cancellationToken)
    {
        var (result, error) = await CalculateAsync(request, cancellationToken);
        return error ?? Ok(result!);
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost]
    public async Task<ActionResult<InvoiceTaxPostingResponse>> Create(
        InvoiceTaxPostingRequest request, CancellationToken cancellationToken)
    {
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();

        if (request.DocumentType is not ("Purchase" or "RaBill") ||
            request.DocumentId <= 0)
            return BadRequest("Select a valid invoice.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRTax:{request.DocumentType}:{request.DocumentId}",
            cancellationToken);
        if (request.DocumentType == "Purchase"
            ? await ProjectFinancialLock.AnyPurchaseClosedAsync(db, [request.DocumentId], cancellationToken)
            : await ProjectFinancialLock.AnyBillClosedAsync(db, [request.DocumentId], cancellationToken))
            return Conflict(ProjectFinancialLock.Message);
        if (await db.InvoiceTaxPostings.AnyAsync(x =>
                x.DocumentType == request.DocumentType &&
                x.DocumentId == request.DocumentId, cancellationToken))
            return Conflict("Tax has already been posted for this invoice.");

        var (result, error) = await CalculateAsync(request, cancellationToken);
        if (error is not null) return error;
        var calculated = result!;

        var entity = new InvoiceTaxPosting
        {
            DocumentType = calculated.DocumentType, DocumentId = calculated.DocumentId,
            InvoiceDate = calculated.InvoiceDate, InvoiceNumber = calculated.InvoiceNumber,
            SellerGstin = calculated.SellerGstin, BuyerGstin = calculated.BuyerGstin,
            SellerStateCode = calculated.SellerStateCode,
            PlaceOfSupplyStateCode = calculated.PlaceOfSupplyStateCode,
            TaxMode = calculated.TaxMode, TaxableAmount = calculated.TaxableAmount,
            Cgst = calculated.Cgst, Sgst = calculated.Sgst, Igst = calculated.Igst,
            GstTotal = calculated.GstTotal, InvoiceTotal = calculated.InvoiceTotal,
            TdsSection = calculated.TdsSection, TdsRate = calculated.TdsRate,
            EstimatedTds = calculated.EstimatedTds, PostedUtc = DateTime.UtcNow,
            PostedByUserId = userId.Value,
            Lines = calculated.Lines.Select(x => new InvoiceTaxLine
            {
                SourceLineId = x.SourceLineId, HsnSac = x.HsnSac,
                TaxableAmount = x.TaxableAmount, GstRate = x.GstRate,
                Cgst = x.Cgst, Sgst = x.Sgst, Igst = x.Igst
            }).ToList()
        };
        db.InvoiceTaxPostings.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 } ||
            (ex.InnerException?.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" &&
             ex.InnerException.Message.Contains("UNIQUE constraint failed", StringComparison.Ordinal)))
        {
            return Conflict("Tax has already been posted for this invoice.");
        }

        return CreatedAtAction(nameof(Get), new { id = entity.Id }, Map(entity));
    }

    private IQueryable<InvoiceTaxPosting>? Filter(
        string? documentType, DateOnly? from, DateOnly? to)
    {
        if ((documentType is not null &&
             documentType is not ("Purchase" or "RaBill")) ||
            (from.HasValue && to.HasValue && from > to))
            return null;

        var query = db.InvoiceTaxPostings.AsNoTracking().AsQueryable();
        if (documentType is not null)
            query = query.Where(x => x.DocumentType == documentType);
        if (from.HasValue)
            query = query.Where(x => x.InvoiceDate >= from.Value);
        if (to.HasValue)
            query = query.Where(x => x.InvoiceDate <= to.Value);
        return query;
    }

    private async Task<(InvoiceTaxPostingResponse? Value, ActionResult? Error)>
        CalculateAsync(InvoiceTaxPostingRequest request, CancellationToken cancellationToken)
    {
        if (!request.ComplianceConfirmed)
            return (null, BadRequest("Confirm verified GST rates and TDS applicability before posting."));
        if (request.DocumentType is not ("Purchase" or "RaBill") ||
            request.DocumentId <= 0 || request.TaxMode is not
                ("IntraState" or "InterState" or "Exempt") ||
            request.Lines is not { Count: >= 1 and <= 50 } ||
            request.TdsRate is < 0 or > 30 ||
            request.TdsRate != decimal.Round(request.TdsRate, 3))
            return (null, BadRequest("Invalid invoice, lines, tax mode or TDS rate."));

        var sellerState = request.SellerStateCode?.Trim() ?? "";
        var placeOfSupply = request.PlaceOfSupplyStateCode?.Trim() ?? "";
        if (!ValidState(sellerState) || !ValidState(placeOfSupply) ||
            (request.TaxMode == "IntraState" && sellerState != placeOfSupply) ||
            (request.TaxMode == "InterState" && sellerState == placeOfSupply))
            return (null, BadRequest("Check seller state, place of supply and intra/inter-state tax mode."));

        var sellerGstin = request.SellerGstin?.Trim().ToUpperInvariant() ?? "";
        var buyerGstin = request.BuyerGstin?.Trim().ToUpperInvariant() ?? "";
        if ((request.TaxMode != "Exempt" && sellerGstin.Length == 0) ||
            (sellerGstin.Length > 0 &&
             (!ValidGstin(sellerGstin) || sellerGstin[..2] != sellerState)) ||
            (buyerGstin.Length > 0 && !ValidGstin(buyerGstin)))
            return (null, BadRequest("Enter correctly formatted GSTIN values matching the seller state."));

        var section = request.TdsSection?.Trim() ?? "";
        if (section.Length > 60 ||
            (request.TdsRate > 0 && string.IsNullOrWhiteSpace(section)) ||
            (request.TdsRate == 0 && section.Length > 0))
            return (null, BadRequest("TDS section is required only when a non-zero TDS rate applies."));

        if (request.Lines.Any(x => x.SourceLineId <= 0 ||
            !Regex.IsMatch(x.HsnSac ?? "", @"^\d{4,8}$") ||
            x.GstRate is < 0 or > 40 ||
            x.GstRate != decimal.Round(x.GstRate, 3) ||
            (request.TaxMode == "Exempt" && x.GstRate != 0)) ||
            request.Lines.Select(x => x.SourceLineId).Distinct().Count() !=
                request.Lines.Count)
            return (null, BadRequest("Each invoice line requires a unique numeric ID, HSN/SAC and verified GST rate."));

        DateOnly date;
        string number;
        List<(int Id, decimal Base)> sourceLines;
        if (request.DocumentType == "Purchase")
        {
            var purchase = await db.PurchaseInvoices.AsNoTracking()
                .Include(x => x.Receipt).Include(x => x.Lines)
                .FirstOrDefaultAsync(x => x.Id == request.DocumentId,
                    cancellationToken);
            if (purchase is null || purchase.Receipt is null)
                return (null, Conflict("Only received purchase invoices can be tax-posted."));
            date = purchase.InvoiceDate;
            number = purchase.InvoiceNumber;
            sourceLines = purchase.Lines.Select(x => (x.Id,
                InvoiceTaxCalculator.RoundMoney(x.Quantity * x.UnitPrice))).ToList();
        }
        else
        {
            var bill = await db.RaBills.AsNoTracking()
                .Include(x => x.Issue).Include(x => x.Lines)
                .FirstOrDefaultAsync(x => x.Id == request.DocumentId,
                    cancellationToken);
            if (bill is null || bill.Issue is null)
                return (null, Conflict("Only issued RA bills can be tax-posted."));
            date = bill.BillDate;
            number = bill.BillNumber;
            sourceLines = bill.Lines.Select(x => (x.Id,
                InvoiceTaxCalculator.RoundMoney(x.Quantity * x.Rate))).ToList();
        }

        if (sourceLines.Count != request.Lines.Count ||
            sourceLines.Select(x => x.Id).ToHashSet().SetEquals(
                request.Lines.Select(x => x.SourceLineId)) == false)
            return (null, BadRequest("Tax lines must match every actual invoice line exactly."));

        var bases = sourceLines.ToDictionary(x => x.Id, x => x.Base);
        var lines = request.Lines.Select(line =>
            InvoiceTaxCalculator.CalculateLine(line.SourceLineId, line.HsnSac,
                bases[line.SourceLineId], line.GstRate, request.TaxMode)).ToList();
        var taxable = lines.Sum(x => x.TaxableAmount);
        if (taxable <= 0)
            return (null, Conflict("Invoice taxable base must be positive."));
        var cgst = lines.Sum(x => x.Cgst);
        var sgst = lines.Sum(x => x.Sgst);
        var igst = lines.Sum(x => x.Igst);
        var gst = cgst + sgst + igst;

        return (new InvoiceTaxPostingResponse(null, request.DocumentType,
            request.DocumentId, date, number, sellerGstin, buyerGstin,
            sellerState, placeOfSupply, request.TaxMode,
            taxable, cgst, sgst, igst, gst, taxable + gst,
            section, request.TdsRate,
            InvoiceTaxCalculator.EstimatedWithholding(taxable, request.TdsRate),
            null, lines), null);
    }

    private static bool ValidState(string code) =>
        code.Length == 2 && int.TryParse(code, out var state) &&
        (state is >= 1 and <= 38 || state == 97);

    private static bool ValidGstin(string gstin) =>
        Regex.IsMatch(gstin, @"^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$");

    private static InvoiceTaxPostingResponse Map(InvoiceTaxPosting tax) =>
        new(tax.Id, tax.DocumentType, tax.DocumentId, tax.InvoiceDate,
            tax.InvoiceNumber, tax.SellerGstin, tax.BuyerGstin, tax.SellerStateCode,
            tax.PlaceOfSupplyStateCode, tax.TaxMode, tax.TaxableAmount,
            tax.Cgst, tax.Sgst, tax.Igst, tax.GstTotal, tax.InvoiceTotal,
            tax.TdsSection, tax.TdsRate, tax.EstimatedTds, tax.PostedUtc,
            tax.Lines.OrderBy(x => x.Id).Select(line =>
                new InvoiceTaxLineResponse(line.SourceLineId, line.HsnSac,
                    line.TaxableAmount, line.GstRate, line.Cgst,
                    line.Sgst, line.Igst,
                    line.Cgst + line.Sgst + line.Igst,
                    line.TaxableAmount + line.Cgst + line.Sgst + line.Igst))
                .ToList());

    private static TaxRegisterRowResponse MapRow(InvoiceTaxPosting tax) =>
        new(tax.Id, tax.DocumentType, tax.DocumentId, tax.InvoiceDate,
            tax.InvoiceNumber, tax.TaxMode, tax.TaxableAmount,
            tax.Cgst, tax.Sgst, tax.Igst, tax.GstTotal,
            tax.InvoiceTotal, tax.TdsSection, tax.EstimatedTds);
}
