using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/purchase-returns")]
public sealed class PurchaseReturnsController(
    ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<PurchaseReturnResponse>>> List(
        [FromQuery] int? purchaseInvoiceId, [FromQuery] int? siteId, [FromQuery] int? warehouseId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 ||
            purchaseInvoiceId is <= 0 || siteId is <= 0 || warehouseId is <= 0 || (siteId.HasValue && warehouseId.HasValue))
            return BadRequest("Invalid filters or pagination.");

        var query = db.PurchaseReturns.AsNoTracking();
        if (purchaseInvoiceId.HasValue)
            query = query.Where(x =>
                x.Line.PurchaseInvoiceId == purchaseInvoiceId.Value);
        if (siteId.HasValue)
            query = query.Where(x =>
                x.Line.PurchaseInvoice.SiteId == siteId.Value);

        if (warehouseId.HasValue) query = query.Where(x => x.Line.PurchaseInvoice.WarehouseId == warehouseId.Value);
        var total = await query.CountAsync(cancellationToken);
        var returns = await WithDetails(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<PurchaseReturnResponse>(
            returns.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PurchaseReturnResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var entry = await WithDetails(db.PurchaseReturns.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return entry is null ? NotFound() : Ok(Map(entry));
    }

    // A return affects both site inventory and supplier payables.
    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost]
    public async Task<ActionResult<PurchaseReturnResponse>> Post(
        PurchaseReturnRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) ||
            request.Quantity != decimal.Round(request.Quantity, 3))
            return BadRequest("Reason and up to three quantity decimals are required.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var invoiceId = await db.PurchaseInvoiceLines.AsNoTracking()
            .Where(x => x.Id == request.PurchaseInvoiceLineId)
            .Select(x => (int?)x.PurchaseInvoiceId)
            .FirstOrDefaultAsync(cancellationToken);
        if (invoiceId is null)
            return BadRequest("Purchase invoice line does not exist.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await stock.LockInvoiceAsync(invoiceId.Value, cancellationToken);

        var invoice = await db.PurchaseInvoices
            .Include(x => x.Receipt)
            .Include(x => x.Supplier)
            .Include(x => x.Site)
            .Include(x => x.Warehouse)
            .Include(x => x.Lines).ThenInclude(x => x.Material)
            .Include(x => x.Lines).ThenInclude(x => x.Returns)
            .Include(x => x.Payments).ThenInclude(x => x.Reversal)
            .Include(x => x.Withholding)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == invoiceId.Value, cancellationToken);

        if (invoice is null || invoice.Receipt is null)
            return Conflict("Only received purchase invoices may be returned.");

        var line = invoice.Lines.FirstOrDefault(
            x => x.Id == request.PurchaseInvoiceLineId);
        if (line is null)
            return BadRequest("Invoice material line does not exist.");

        var returnedQty = line.Returns.Sum(x => x.Quantity);
        var remainingQty = line.Quantity - returnedQty;
        if (request.Quantity > remainingQty)
            return Conflict("Return quantity exceeds unreturned invoice quantity.");

        await stock.LockLocationAsync(invoice.SiteId, invoice.WarehouseId, line.MaterialId, cancellationToken);
        var balances = await stock.ReadBalancesAsync(
            invoice.SiteId is int sid ? [sid] : [], [line.MaterialId], cancellationToken,
            invoice.WarehouseId is int wid ? [wid] : []);
        if (!balances.TryGetValue((invoice.SiteId, invoice.WarehouseId, line.MaterialId), out var position) ||
            position.Quantity < request.Quantity)
            return Conflict("Insufficient stock at the original purchase location.");

        var lineAmount = Money(line.Quantity * line.UnitPrice);
        var priorAmount = line.Returns.Sum(x => x.Amount);
        var returnAmount = request.Quantity == remainingQty
            ? lineAmount - priorAmount
            : Math.Min(Money(request.Quantity * line.UnitPrice),
                lineAmount - priorAmount);

        var invoiceAmount = invoice.Lines.Sum(x =>
            Money(x.Quantity * x.UnitPrice));
        var previousReturns = invoice.Lines.Sum(x =>
            x.Returns.Sum(entry => entry.Amount));
        var settled = invoice.Payments.Where(x => x.Reversal == null).Sum(x => x.Amount) +
            (invoice.Withholding?.Amount ?? 0m);
        if (invoiceAmount - previousReturns - returnAmount < settled)
            return Conflict("Refund or supplier credit adjustment is required before returning paid stock.");

        var entry = new PurchaseReturn
        {
            PurchaseInvoiceLineId = line.Id,
            Quantity = request.Quantity,
            Amount = returnAmount,
            Reason = request.Reason.Trim(),
            PostedUtc = DateTime.UtcNow,
            PostedByUserId = userId.Value
        };

        db.PurchaseReturns.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        entry.Line = line;
        line.PurchaseInvoice = invoice;
        return CreatedAtAction(nameof(Get), new { id = entry.Id }, Map(entry));
    }

    private static decimal Money(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static IQueryable<PurchaseReturn> WithDetails(
        IQueryable<PurchaseReturn> query) =>
        query.Include(x => x.Line).ThenInclude(x => x.Material)
            .Include(x => x.Line).ThenInclude(x => x.PurchaseInvoice)
            .ThenInclude(x => x.Supplier)
            .Include(x => x.Line).ThenInclude(x => x.PurchaseInvoice)
            .ThenInclude(x => x.Site)
            .Include(x => x.Line).ThenInclude(x => x.PurchaseInvoice).ThenInclude(x => x.Warehouse);

    private static PurchaseReturnResponse Map(PurchaseReturn item)
    {
        var line = item.Line;
        var invoice = line.PurchaseInvoice;
        return new PurchaseReturnResponse(
            item.Id, invoice.Id, line.Id, invoice.SupplierId,
            invoice.Supplier.Name, invoice.InvoiceNumber,
            invoice.SiteId, invoice.Site?.Name, line.MaterialId,
            line.Material.Name, line.Unit, item.Quantity,
            item.Amount, item.Reason, item.PostedUtc, invoice.WarehouseId, invoice.Warehouse?.Name);
    }
}
