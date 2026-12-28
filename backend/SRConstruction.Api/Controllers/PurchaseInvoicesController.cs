using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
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
[Route("api/purchase-invoices")]
public sealed class PurchaseInvoicesController(
    ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<PurchaseInvoiceResponse>>> List(
        [FromQuery] int? supplierId, [FromQuery] int? siteId, [FromQuery] int? warehouseId,
        [FromQuery] int? projectId, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
            supplierId is <= 0 || siteId is <= 0 || projectId is <= 0 || warehouseId is <= 0 ||
            (warehouseId.HasValue && (siteId.HasValue || projectId.HasValue)) ||
            (status is not null && status is not ("Draft" or "Received" or "Cancelled")))
            return BadRequest("Invalid filter or pagination.");

        var query = db.PurchaseInvoices.AsNoTracking();
        if (status == "Draft") query = query.Where(x => x.Receipt == null && x.CancelledUtc == null);
        if (status == "Cancelled") query = query.Where(x => x.CancelledUtc != null);
        if (status == "Received") query = query.Where(x => x.Receipt != null);
        if (supplierId.HasValue)
            query = query.Where(x => x.SupplierId == supplierId.Value);
        if (siteId.HasValue)
            query = query.Where(x => x.SiteId == siteId.Value);
        if (projectId.HasValue)
            query = query.Where(x => x.Site != null && x.Site.ProjectId == projectId.Value);
        if (warehouseId.HasValue) query = query.Where(x => x.WarehouseId == warehouseId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.InvoiceNumber.Contains(term) ||
                                     x.Supplier.Name.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var invoices = await WithDetails(query)
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<PurchaseInvoiceResponse>(
            invoices.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PurchaseInvoiceResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var invoice = await WithDetails(db.PurchaseInvoices.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return invoice is null ? NotFound() : Ok(Map(invoice));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public Task<ActionResult<PurchaseInvoiceResponse>> Create(
        PurchaseInvoiceDraftRequest request, CancellationToken cancellationToken) =>
        SaveDraft(null, request, cancellationToken);

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPut("{id:int}")]
    public Task<ActionResult<PurchaseInvoiceResponse>> Update(
        int id, PurchaseInvoiceDraftRequest request, CancellationToken cancellationToken) =>
        SaveDraft(id, request, cancellationToken);

    private async Task<ActionResult<PurchaseInvoiceResponse>> SaveDraft(
        int? id, PurchaseInvoiceDraftRequest request, CancellationToken cancellationToken)
    {
        // The existing endpoints already require SupplierEditors. Immediate receipt
        // additionally requires StockEditors: currently only Admin has both roles.
        if (request.ReceiveNow && !User.IsInRole(UserRoles.Admin))
            return Forbid();

        if (request.InvoiceDate == default ||
            string.IsNullOrWhiteSpace(request.InvoiceNumber) ||
            request.Lines is not { Count: >= 1 and <= 50 } || request.Lines.Any(x => x is null))
            return BadRequest("Invoice number, date and 1–50 lines are required.");

        var materialIds = request.Lines.Select(x => x.MaterialId).ToArray();
        if (materialIds.Distinct().Count() != materialIds.Length)
            return BadRequest("Each material must appear once per invoice.");

        if (request.SiteId.HasValue == request.WarehouseId.HasValue)
            return BadRequest("Select exactly one site or warehouse.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (id is int lockInvoiceId)
            await stock.LockInvoiceAsync(lockInvoiceId, cancellationToken);
        // Same invoice-then-location ordering as the existing Receive action.
        // Acquire stock locks before reads so validation/posting form one atomic operation.
        if (request.ReceiveNow)
            foreach (var materialId in materialIds.Order())
                await stock.LockLocationAsync(request.SiteId, request.WarehouseId, materialId, cancellationToken);

        PurchaseInvoice? existing = null;
        if (id is int invoiceId)
        {
            existing = await WithDetails(db.PurchaseInvoices)
                .FirstOrDefaultAsync(x => x.Id == invoiceId, cancellationToken);
            if (existing is null) return NotFound();
            if (existing.Receipt is not null || existing.CancelledUtc.HasValue)
                return Conflict("Only an active purchase draft can be edited.");
            if (!MatchesDraftVersion(existing))
                return Conflict("Purchase draft changed. Close and reopen the invoice before continuing.");
        }
        var supplier = await db.Suppliers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.SupplierId, cancellationToken);
        if (supplier is null)
            return BadRequest("Supplier does not exist.");
        if (!supplier.IsActive)
            return Conflict("Supplier must be active.");

        if (request.Lines.Any(x => decimal.Round(x.Quantity, 3) != x.Quantity ||
            decimal.Round(x.UnitPrice, 2) != x.UnitPrice))
            return BadRequest("Invalid quantity or unit price precision.");
        Site? site = null;
        Warehouse? warehouse = null;
        if (request.SiteId is int siteId)
        {
            site = await db.Sites.AsNoTracking().Include(x => x.Project)
                .FirstOrDefaultAsync(x => x.Id == siteId, cancellationToken);
            if (site is null) return BadRequest("Site does not exist.");
            if (!site.IsActive || !site.Project.IsActive) return Conflict("Site and project must be active.");
        }
        else if (request.WarehouseId is int warehouseId)
        {
            warehouse = await db.Warehouses.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == warehouseId, cancellationToken);
            if (warehouse is null) return BadRequest("Warehouse does not exist.");
            if (!warehouse.IsActive) return Conflict("Warehouse must be active.");
        }

        var materials = await db.Materials.AsNoTracking()
            .Where(x => materialIds.Contains(x.Id)).ToListAsync(cancellationToken);
        if (materials.Count != materialIds.Length)
            return BadRequest("One or more materials do not exist.");
        if (materials.Any(x => !x.IsActive))
            return Conflict("All materials must be active.");

        var number = request.InvoiceNumber.Trim().ToUpperInvariant();
        if (await db.PurchaseInvoices.AnyAsync(
                x => x.SupplierId == request.SupplierId &&
                     x.InvoiceNumber == number && x.CancelledUtc == null && x.Id != (id ?? 0), cancellationToken))
            return Conflict("Supplier invoice number already exists.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var materialById = materials.ToDictionary(x => x.Id);
        var invoice = existing ?? new PurchaseInvoice
        {
            CreatedUtc = DateTime.UtcNow,
            CreatedByUserId = userId.Value
        };
        invoice.SupplierId = request.SupplierId;
        invoice.SiteId = request.SiteId;
        invoice.WarehouseId = request.WarehouseId;
        invoice.InvoiceNumber = number;
        invoice.InvoiceDate = request.InvoiceDate;
        invoice.Notes = request.Notes?.Trim() ?? "";

        foreach (var removed in invoice.Lines.Where(x => !materialIds.Contains(x.MaterialId)).ToArray())
        {
            invoice.Lines.Remove(removed);
            db.PurchaseInvoiceLines.Remove(removed);
        }
        var existingLines = invoice.Lines.ToDictionary(x => x.MaterialId);
        foreach (var line in request.Lines)
        {
            if (!existingLines.TryGetValue(line.MaterialId, out var savedLine))
            {
                savedLine = new PurchaseInvoiceLine { MaterialId = line.MaterialId };
                invoice.Lines.Add(savedLine);
            }
            savedLine.Quantity = line.Quantity;
            savedLine.UnitPrice = line.UnitPrice;
            savedLine.Unit = materialById[line.MaterialId].Unit;
        }
        if (existing is null) db.PurchaseInvoices.Add(invoice);
        if (request.ReceiveNow)
        {
            // Posted balances/payables are derived from a receipt. Saving both
            // entities with the lines in this transaction prevents partial drafts.
            invoice.Receipt = NewReceipt(invoice, userId.Value);
            db.PurchaseReceipts.Add(invoice.Receipt);
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Supplier invoice number already exists.");
        }

        var saved = await WithDetails(db.PurchaseInvoices.AsNoTracking())
            .SingleAsync(x => x.Id == invoice.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if (existing is not null) return Ok(Map(saved));
        return CreatedAtAction(nameof(Get), new { id = saved.Id }, Map(saved));
    }


    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<PurchaseInvoiceResponse>> Cancel(
        int id, PurchaseDraftCancellationRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason)) return BadRequest("Cancellation reason is required.");
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockInvoiceAsync(id, cancellationToken);
        var invoice = await WithDetails(db.PurchaseInvoices)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (invoice is null) return NotFound();
        if (invoice.Receipt is not null) return Conflict("A received purchase invoice cannot be cancelled.");
        if (invoice.CancelledUtc.HasValue) return Conflict("This purchase draft has already been cancelled.");
        if (!MatchesDraftVersion(invoice))
            return Conflict("Purchase draft changed. Close and reopen the invoice before continuing.");

        invoice.CancelledUtc = DateTime.UtcNow;
        invoice.CancelledByUserId = userId.Value;
        invoice.CancellationReason = request.Reason.Trim();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(Map(invoice));
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("{id:int}/receive")]
    public async Task<ActionResult<PurchaseReceiptResponse>> Receive(
        int id, CancellationToken cancellationToken)
    {
        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        // Discover lock coordinates without retaining serializable database locks.
        var keys = await db.PurchaseInvoiceLines.AsNoTracking().Where(x => x.PurchaseInvoiceId == id)
            .Select(x => new { x.PurchaseInvoice.SiteId, x.PurchaseInvoice.WarehouseId, x.MaterialId })
            .Distinct().ToListAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        await stock.LockInvoiceAsync(id, cancellationToken);
        foreach (var key in keys.OrderBy(x => x.MaterialId))
            await stock.LockLocationAsync(key.SiteId, key.WarehouseId, key.MaterialId, cancellationToken);

        var invoice = await WithDetails(db.PurchaseInvoices)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (invoice is null)
            return NotFound();
        if (invoice.CancelledUtc.HasValue)
            return Conflict("A cancelled purchase draft cannot be received.");
        if (invoice.Receipt is not null)
            return Conflict("This purchase invoice has already been received.");
        if (!MatchesDraftVersion(invoice))
            return Conflict("Purchase draft changed. Close and reopen the invoice before continuing.");
        if (!invoice.Supplier.IsActive)
            return Conflict("Supplier is inactive. Reactivate the supplier before receiving materials.");
        if (!(invoice.Site is { IsActive: true } && invoice.Site.Project.IsActive || invoice.Warehouse is { IsActive: true }))
            return Conflict("Stock location or its project is inactive. Reactivate it before receiving materials.");
        var invalidLine = invoice.Lines.FirstOrDefault(x => !x.Material.IsActive ||
            !string.Equals(x.Unit, x.Material.Unit, StringComparison.OrdinalIgnoreCase));
        if (invalidLine is not null)
            return Conflict($"Material {invalidLine.Material.Code} is inactive or its unit has changed. Review the material master before receiving.");

        // A concurrent draft edit may have changed the lock coordinates.
        if (keys.Count != invoice.Lines.Count || invoice.Lines.Any(line => !keys.Any(key =>
            key.SiteId == invoice.SiteId && key.WarehouseId == invoice.WarehouseId && key.MaterialId == line.MaterialId)))
            return Conflict("Purchase draft changed. Close and reopen the invoice before continuing.");

        var receipt = NewReceipt(invoice, userId.Value);
        db.PurchaseReceipts.Add(receipt);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("This purchase invoice has already been received.");
        }

        return CreatedAtAction(nameof(GetReceipt), new { id = receipt.Id },
            new PurchaseReceiptResponse(
                receipt.Id, invoice.Id, invoice.SiteId, invoice.InvoiceNumber,
                receipt.ReceivedUtc, Total(invoice), invoice.WarehouseId));
    }

    private static PurchaseReceipt NewReceipt(PurchaseInvoice invoice, int userId) => new()
    {
        Invoice = invoice,
        ReceivedByUserId = userId,
        ReceivedUtc = DateTime.UtcNow
    };

    [HttpGet("receipts/{id:int}")]
    public async Task<ActionResult<PurchaseReceiptResponse>> GetReceipt(
        int id, CancellationToken cancellationToken)
    {
        var receipt = await db.PurchaseReceipts.AsNoTracking()
            .Include(x => x.Invoice).ThenInclude(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return receipt is null ? NotFound() : Ok(new PurchaseReceiptResponse(
            receipt.Id, receipt.PurchaseInvoiceId, receipt.Invoice.SiteId,
            receipt.Invoice.InvoiceNumber, receipt.ReceivedUtc, Total(receipt.Invoice), receipt.Invoice.WarehouseId));
    }

    // The browser sends the reviewed draft version for edits and receipts.
    // Preserve legacy API callers which do not supply an If-Match header.
    private bool MatchesDraftVersion(PurchaseInvoice invoice)
    {
        var expected = Request.Headers["If-Match"].ToString();
        return string.IsNullOrEmpty(expected) ||
            string.Equals(expected, "\"" + DraftVersion(invoice) + "\"", StringComparison.Ordinal);
    }

    private static string DraftVersion(PurchaseInvoice invoice) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            invoice.Id, invoice.SupplierId, invoice.SiteId, invoice.WarehouseId,
            invoice.InvoiceNumber, invoice.InvoiceDate, invoice.Notes,
            Lines = invoice.Lines.OrderBy(x => x.MaterialId).Select(x => new
            {
                x.Id, x.MaterialId, x.Unit,
                Quantity = x.Quantity.ToString("G29", System.Globalization.CultureInfo.InvariantCulture),
                UnitPrice = x.UnitPrice.ToString("G29", System.Globalization.CultureInfo.InvariantCulture)
            })
        })));

    private static decimal Total(PurchaseInvoice invoice) =>
        invoice.Lines.Sum(x => decimal.Round(x.Quantity * x.UnitPrice, 2,
            MidpointRounding.AwayFromZero));

    private static IQueryable<PurchaseInvoice> WithDetails(
        IQueryable<PurchaseInvoice> query) =>
        query.AsSplitQuery().Include(x => x.Payments).ThenInclude(x => x.Reversal)
            .Include(x => x.Lines).ThenInclude(x => x.Returns)
            .Include(x => x.Receipt)
            .Include(x => x.Withholding)
            .Include(x => x.Supplier)
            .Include(x => x.Site).ThenInclude(x => x!.Project)
            .Include(x => x.Warehouse)
            .Include(x => x.Lines).ThenInclude(x => x.Material);

    private static PurchaseInvoiceResponse Map(PurchaseInvoice invoice)
    {
        var lines = invoice.Lines.OrderBy(x => x.Id)
            .Select(x => new PurchaseInvoiceLineResponse(
                x.Id, x.MaterialId, x.Material.Code, x.Material.Name,
                x.Unit, x.Quantity, x.UnitPrice,
                decimal.Round(x.Quantity * x.UnitPrice, 2,
                    MidpointRounding.AwayFromZero),
                x.Returns.Sum(r => r.Quantity),
                x.Quantity - x.Returns.Sum(r => r.Quantity))).ToList();

        var returnedAmount = invoice.Lines.Sum(x => x.Returns.Sum(r => r.Amount));
        return new PurchaseInvoiceResponse(
            invoice.Id, invoice.SupplierId, invoice.Supplier.Name,
            invoice.SiteId, invoice.Site?.Name, invoice.Site?.ProjectId,
            invoice.Site?.Project.Name, invoice.InvoiceNumber,
            invoice.InvoiceDate, invoice.Notes,
            invoice.CancelledUtc.HasValue ? "Cancelled" : invoice.Receipt is null ? "Draft" : "Received",
            lines.Sum(x => x.Amount), invoice.CreatedUtc, lines,
            invoice.Receipt is null ? null :
                lines.Sum(x => x.Amount) - returnedAmount -
                    invoice.Payments.Where(x => x.Reversal == null).Sum(x => x.Amount) -
                    (invoice.Withholding?.Amount ?? 0m),
            returnedAmount, invoice.WarehouseId, invoice.Warehouse?.Name,
            invoice.Receipt is null && invoice.CancelledUtc is null ? DraftVersion(invoice) : null,
            invoice.CancelledUtc, invoice.CancelledByUserId, invoice.CancellationReason);
    }
}
