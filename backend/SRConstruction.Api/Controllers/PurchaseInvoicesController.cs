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
            (status is not null && status is not ("Draft" or "Received")))
            return BadRequest("Invalid filter or pagination.");

        var query = db.PurchaseInvoices.AsNoTracking();
        if (status == "Draft") query = query.Where(x => x.Receipt == null);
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
    public async Task<ActionResult<PurchaseInvoiceResponse>> Create(
        PurchaseInvoiceDraftRequest request, CancellationToken cancellationToken)
    {
        if (request.InvoiceDate == default ||
            string.IsNullOrWhiteSpace(request.InvoiceNumber) ||
            request.Lines is not { Count: >= 1 and <= 50 } || request.Lines.Any(x => x is null))
            return BadRequest("Invoice number, date and 1–50 lines are required.");

        var materialIds = request.Lines.Select(x => x.MaterialId).ToArray();
        if (materialIds.Distinct().Count() != materialIds.Length)
            return BadRequest("Each material must appear once per invoice.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var supplier = await db.Suppliers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.SupplierId, cancellationToken);
        if (supplier is null)
            return BadRequest("Supplier does not exist.");
        if (!supplier.IsActive)
            return Conflict("Supplier must be active.");

        if (request.SiteId.HasValue == request.WarehouseId.HasValue)
            return BadRequest("Select exactly one site or warehouse.");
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
                     x.InvoiceNumber == number, cancellationToken))
            return Conflict("Supplier invoice number already exists.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var materialById = materials.ToDictionary(x => x.Id);
        var invoice = new PurchaseInvoice
        {
            SupplierId = request.SupplierId,
            SiteId = request.SiteId,
            WarehouseId = request.WarehouseId,
            InvoiceNumber = number,
            InvoiceDate = request.InvoiceDate,
            Notes = request.Notes?.Trim() ?? "",
            CreatedUtc = DateTime.UtcNow,
            CreatedByUserId = userId.Value,
            Lines = request.Lines.Select(line => new PurchaseInvoiceLine
            {
                MaterialId = line.MaterialId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                Unit = materialById[line.MaterialId].Unit
            }).ToList()
        };

        db.PurchaseInvoices.Add(invoice);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Supplier invoice number already exists.");
        }

        await transaction.CommitAsync(cancellationToken);
        invoice.Supplier = supplier;
        invoice.Site = site;
        invoice.Warehouse = warehouse;
        foreach (var line in invoice.Lines)
            line.Material = materialById[line.MaterialId];

        return CreatedAtAction(nameof(Get), new { id = invoice.Id }, Map(invoice));
    }


    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("{id:int}/receive")]
    public async Task<ActionResult<PurchaseReceiptResponse>> Receive(
        int id, CancellationToken cancellationToken)
    {
        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        await stock.LockInvoiceAsync(id, cancellationToken);

        var invoice = await WithDetails(db.PurchaseInvoices)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (invoice is null)
            return NotFound();
        if (invoice.Receipt is not null)
            return Conflict("This purchase invoice has already been received.");
        if (!invoice.Supplier.IsActive)
            return Conflict("Supplier is inactive. Reactivate the supplier before receiving materials.");
        if (!(invoice.Site is { IsActive: true } && invoice.Site.Project.IsActive || invoice.Warehouse is { IsActive: true }))
            return Conflict("Stock location or its project is inactive. Reactivate it before receiving materials.");
        var invalidLine = invoice.Lines.FirstOrDefault(x => !x.Material.IsActive ||
            !string.Equals(x.Unit, x.Material.Unit, StringComparison.OrdinalIgnoreCase));
        if (invalidLine is not null)
            return Conflict($"Material {invalidLine.Material.Code} is inactive or its unit has changed. Review the material master before receiving.");

        // Lock in consistent order to avoid deadlocks across overlapping receipts.
        foreach (var materialId in invoice.Lines.Select(x => x.MaterialId).OrderBy(x => x))
            await stock.LockLocationAsync(invoice.SiteId, invoice.WarehouseId, materialId, cancellationToken);

        var receipt = new PurchaseReceipt
        {
            PurchaseInvoiceId = invoice.Id,
            ReceivedByUserId = userId.Value,
            ReceivedUtc = DateTime.UtcNow
        };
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
            invoice.Receipt is null ? "Draft" : "Received",
            lines.Sum(x => x.Amount), invoice.CreatedUtc, lines,
            invoice.Receipt is null ? null :
                lines.Sum(x => x.Amount) - returnedAmount -
                    invoice.Payments.Where(x => x.Reversal == null).Sum(x => x.Amount) -
                    (invoice.Withholding?.Amount ?? 0m),
            returnedAmount, invoice.WarehouseId, invoice.Warehouse?.Name);
    }
}
