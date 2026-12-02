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
[Route("api/supplier-tds-withholdings")]
public sealed class SupplierTdsWithholdingsController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SupplierTdsWithholdingResponse>>> List(
        [FromQuery] int? purchaseInvoiceId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (purchaseInvoiceId is <= 0 || page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Invalid withholding filters.");

        var query = db.SupplierTdsWithholdings.AsNoTracking();
        if (purchaseInvoiceId.HasValue)
            query = query.Where(x => x.PurchaseInvoiceId == purchaseInvoiceId.Value);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => Map(x)).ToListAsync(cancellationToken);
        return Ok(new PagedResult<SupplierTdsWithholdingResponse>(
            rows, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupplierTdsWithholdingResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var x = await db.SupplierTdsWithholdings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return x is null ? NotFound() : Ok(Map(x));
    }

    [HttpGet("summary")]
    public async Task<ActionResult<object>> Summary(
        CancellationToken cancellationToken)
    {
        var amounts = await db.SupplierTdsWithholdings.AsNoTracking()
            .Select(x => x.Amount).ToListAsync(cancellationToken);
        return Ok(new
        {
            Records = amounts.Count,
            WithheldTotal = amounts.Sum(),
            PendingGovernmentDeposit = amounts.Sum()
        });
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost]
    public async Task<ActionResult<SupplierTdsWithholdingResponse>> Post(
        SupplierTdsWithholdingRequest request, CancellationToken cancellationToken)
    {
        if (!request.ComplianceConfirmed || request.DeductionDate == default ||
            string.IsNullOrWhiteSpace(request.Reference) ||
            request.Reference.Trim().Length > 100)
            return BadRequest("Verified TDS applicability, deduction date and unique reference are required.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();

        var projects = await ProjectFinancialLock.ReceivedPurchaseProjectIdsAsync(db, [request.PurchaseInvoiceId], cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await ProjectFinancialLock.LockProjectsAsync(posting, projects, cancellationToken);
        await posting.LockInvoiceAsync(request.PurchaseInvoiceId, cancellationToken);
        await posting.LockAsync($"SRTax:Purchase:{request.PurchaseInvoiceId}",
            cancellationToken);

        var invoice = await db.PurchaseInvoices
            .Include(x => x.Receipt)
            .Include(x => x.Lines).ThenInclude(x => x.Returns)
            .Include(x => x.Payments).ThenInclude(x => x.Reversal)
            .Include(x => x.Withholding)
            .FirstOrDefaultAsync(x => x.Id == request.PurchaseInvoiceId,
                cancellationToken);
        if (invoice is null || invoice.Receipt is null)
            return Conflict("Only a received purchase invoice can have supplier TDS.");
        if (await ProjectFinancialLock.AnyPurchaseClosedAsync(db, [request.PurchaseInvoiceId], cancellationToken))
            return Conflict(ProjectFinancialLock.Message);
        if (invoice.Withholding is not null)
            return Conflict("TDS has already been withheld for this invoice.");
        if (request.DeductionDate < invoice.InvoiceDate)
            return BadRequest("Deduction date cannot precede the original invoice date.");

        var tax = await db.InvoiceTaxPostings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.DocumentType == "Purchase" &&
                x.DocumentId == invoice.Id, cancellationToken);
        if (tax is null || tax.TdsRate <= 0 || string.IsNullOrWhiteSpace(tax.TdsSection))
            return Conflict("Post a verified non-zero TDS tax snapshot first.");

        if (request.DeductionDate >= new DateOnly(2026, 4, 1) &&
            !tax.TdsSection.Contains("393", StringComparison.Ordinal))
            return Conflict("For deductions from April 2026, verify the applicable section 393 table item.");

        var total = invoice.Lines.Sum(x => InvoiceTaxCalculator.RoundMoney(
            x.Quantity * x.UnitPrice));
        var returns = invoice.Lines.Sum(x => x.Returns.Sum(r => r.Amount));
        var netBase = total - returns;
        var deduction = InvoiceTaxCalculator.EstimatedWithholding(
            netBase, tax.TdsRate);
        var paid = invoice.Payments.Where(x => x.Reversal is null).Sum(x => x.Amount);
        var outstanding = netBase - paid;
        if (deduction <= 0 || deduction > outstanding)
            return Conflict("Verified deduction is zero or exceeds unpaid supplier balance.");

        var reference = request.Reference.Trim().ToUpperInvariant();
        if (await db.SupplierTdsWithholdings.AnyAsync(
            x => x.Reference == reference, cancellationToken))
            return Conflict("Withholding reference already recorded.");

        var withheld = new SupplierTdsWithholding
        {
            PurchaseInvoiceId = invoice.Id,
            InvoiceTaxPostingId = tax.Id,
            DeductionDate = request.DeductionDate,
            Reference = reference,
            Section = tax.TdsSection,
            TaxableBase = netBase,
            Rate = tax.TdsRate,
            Amount = deduction,
            PostedUtc = DateTime.UtcNow,
            PostedByUserId = userId.Value
        };
        db.SupplierTdsWithholdings.Add(withheld);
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
            return Conflict("Duplicate TDS withholding or reference.");
        }

        return CreatedAtAction(nameof(Get), new { id = withheld.Id }, Map(withheld));
    }

    private static SupplierTdsWithholdingResponse Map(SupplierTdsWithholding x) =>
        new(x.Id, x.PurchaseInvoiceId, x.InvoiceTaxPostingId,
            x.DeductionDate, x.Reference, x.Section,
            x.TaxableBase, x.Rate, x.Amount, x.PostedUtc);
}
