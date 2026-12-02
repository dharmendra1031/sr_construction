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
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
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

    [HttpGet("vouchers")]
    public async Task<ActionResult<PagedResult<PurchaseReturnVoucherResponse>>> ListVouchers(
        [FromQuery] int? purchaseInvoiceId, [FromQuery] int? siteId, [FromQuery] int? warehouseId,
        [FromQuery] int? projectId, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
            purchaseInvoiceId is <= 0 || siteId is <= 0 || warehouseId is <= 0 || projectId is <= 0 ||
            (warehouseId.HasValue && (siteId.HasValue || projectId.HasValue)))
            return BadRequest("Invalid filters or pagination.");
        var all = db.PurchaseReturns.AsNoTracking();
        var roots = all.Where(x => x.VoucherId == null);
        if (purchaseInvoiceId.HasValue) roots = roots.Where(x => x.Line.PurchaseInvoiceId == purchaseInvoiceId);
        if (siteId.HasValue) roots = roots.Where(x => x.Line.PurchaseInvoice.SiteId == siteId);
        if (warehouseId.HasValue) roots = roots.Where(x => x.Line.PurchaseInvoice.WarehouseId == warehouseId);
        if (projectId.HasValue) roots = roots.Where(x => x.Line.PurchaseInvoice.Site != null &&
            x.Line.PurchaseInvoice.Site.ProjectId == projectId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            if (term.StartsWith("RET-", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(term[4..], out var voucherId) && voucherId > 0)
                roots = roots.Where(x => x.Id == voucherId);
            else
                roots = roots.Where(x => x.Line.PurchaseInvoice.InvoiceNumber.Contains(term) ||
                    x.Line.PurchaseInvoice.Supplier.Name.Contains(term) ||
                    x.Line.PurchaseInvoice.Supplier.Code.Contains(term) ||
                    all.Any(line => (line.Id == x.Id || line.VoucherId == x.Id) &&
                        (line.Line.Material.Name.Contains(term) || line.Line.Material.Code.Contains(term))));
        }
        var total = await roots.CountAsync(cancellationToken);
        var ids = await roots.OrderByDescending(x => x.Id).Skip((page - 1) * pageSize)
            .Take(pageSize).Select(x => x.Id).ToListAsync(cancellationToken);
        var rows = await WithDetails(all.Where(x => ids.Contains(x.Id) ||
            (x.VoucherId.HasValue && ids.Contains(x.VoucherId.Value)))).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var groups = rows.ToLookup(x => x.VoucherId ?? x.Id);
        return Ok(new PagedResult<PurchaseReturnVoucherResponse>(
            ids.Select(id => MapVoucher(groups[id].ToList())).ToList(), total, page, pageSize));
    }

    [HttpGet("vouchers/{id:int}")]
    public async Task<ActionResult<PurchaseReturnVoucherResponse>> GetVoucher(int id, CancellationToken cancellationToken)
    {
        var rows = await ReadVoucher(id, cancellationToken);
        return rows.Count == 0 || rows[0].Id != id || rows[0].VoucherId != null ? NotFound() : Ok(MapVoucher(rows));
    }

    // Both entry points use the same stock and supplier-payable posting rules.
    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost]
    public async Task<ActionResult<PurchaseReturnResponse>> Post(PurchaseReturnRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty) return BadRequest("Request ID must not be empty.");
        var invoiceId = await db.PurchaseInvoiceLines.AsNoTracking()
            .Where(x => x.Id == request.PurchaseInvoiceLineId)
            .Select(x => (int?)x.PurchaseInvoiceId).FirstOrDefaultAsync(cancellationToken);
        if (invoiceId is null) return BadRequest("Purchase invoice line does not exist.");
        var (error, rows, replay) = await PostCore(invoiceId.Value, request.Reason,
            [new PurchaseReturnLineRequest { PurchaseInvoiceLineId = request.PurchaseInvoiceLineId, Quantity = request.Quantity }],
            request.RequestId, cancellationToken);
        if (error is not null) return error;
        var result = Map(rows![0]);
        return replay ? Ok(result) : CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("vouchers")]
    public async Task<ActionResult<PurchaseReturnVoucherResponse>> PostVoucher(PurchaseReturnVoucherRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty) return BadRequest("Request ID is required.");
        var (error, rows, replay) = await PostCore(request.PurchaseInvoiceId, request.Reason, request.Lines,
            request.RequestId, cancellationToken);
        if (error is not null) return error;
        var voucher = MapVoucher(rows!);
        return replay ? Ok(voucher) : CreatedAtAction(nameof(GetVoucher), new { id = voucher.Id }, voucher);
    }

    private async Task<(ActionResult? Error, List<PurchaseReturn>? Rows, bool Replay)> PostCore(
        int invoiceId, string reason, List<PurchaseReturnLineRequest> requested, Guid? requestId, CancellationToken cancellationToken)
    {
        if (invoiceId <= 0 || string.IsNullOrWhiteSpace(reason) || reason.Length > 200 || requested is null ||
            requested.Count is < 1 or > 50 || requested.Any(x => x is null || x.PurchaseInvoiceLineId <= 0 ||
                x.Quantity is < 0.001m or > 1000000m || decimal.Round(x.Quantity, 3) != x.Quantity) ||
            requested.Select(x => x.PurchaseInvoiceLineId).Distinct().Count() != requested.Count)
            return (BadRequest("Reason and 1–50 distinct invoice lines with valid quantities are required."), null, false);
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return (Unauthorized(), null, false);
        reason = reason.Trim();
        var lineIds = requested.Select(x => x.PurchaseInvoiceLineId).ToArray();
        var keys = await db.PurchaseInvoiceLines.AsNoTracking()
            .Where(x => x.PurchaseInvoiceId == invoiceId && lineIds.Contains(x.Id))
            .Select(x => new { x.Id, x.PurchaseInvoice.SiteId, x.PurchaseInvoice.WarehouseId, x.MaterialId })
            .ToListAsync(cancellationToken);
        var projects = await ProjectFinancialLock.ReceivedPurchaseProjectIdsAsync(db, [invoiceId], cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await ProjectFinancialLock.LockProjectsAsync(stock, projects, cancellationToken);
        if (requestId.HasValue)
            await stock.LockAsync($"SRReturnRequest:{requestId}", cancellationToken);
        await stock.LockInvoiceAsync(invoiceId, cancellationToken);
        foreach (var key in keys.OrderBy(x => x.MaterialId))
            await stock.LockLocationAsync(key.SiteId, key.WarehouseId, key.MaterialId, cancellationToken);
        if (requestId.HasValue)
        {
            var existing = await db.PurchaseReturns.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == requestId, cancellationToken);
            if (existing is not null)
            {
                var previous = await ReadVoucher(existing.Id, cancellationToken);
                if (existing.PostedByUserId != userId || previous[0].Line.PurchaseInvoiceId != invoiceId ||
                    existing.Reason != reason || previous.Count != requested.Count || requested.Any(line =>
                        !previous.Any(x => x.PurchaseInvoiceLineId == line.PurchaseInvoiceLineId && x.Quantity == line.Quantity)))
                    return (Conflict("Return request already belongs to a different voucher."), null, false);
                await transaction.CommitAsync(cancellationToken);
                return (null, previous, true);
            }
        }
        var invoice = await db.PurchaseInvoices
            .Include(x => x.Receipt).Include(x => x.Supplier).Include(x => x.Site).Include(x => x.Warehouse)
            .Include(x => x.Lines).ThenInclude(x => x.Material)
            .Include(x => x.Lines).ThenInclude(x => x.Returns)
            .Include(x => x.Payments).ThenInclude(x => x.Reversal).Include(x => x.Withholding)
            .AsSplitQuery().FirstOrDefaultAsync(x => x.Id == invoiceId, cancellationToken);
        if (invoice is null || invoice.Receipt is null)
            return (Conflict("Only received purchase invoices may be returned."), null, false);
        if (await ProjectFinancialLock.AnyPurchaseClosedAsync(db, [invoiceId], cancellationToken))
            return (Conflict(ProjectFinancialLock.Message), null, false);
        if (requested.Any(x => !invoice.Lines.Any(line => line.Id == x.PurchaseInvoiceLineId)))
            return (BadRequest("All return lines must belong to the selected invoice."), null, false);
        var selected = requested.Select(x => (Request: x, Line: invoice.Lines.Single(line => line.Id == x.PurchaseInvoiceLineId))).ToList();
        var materialIds = selected.Select(x => x.Line.MaterialId).Distinct().OrderBy(x => x).ToArray();
        if (keys.Count != selected.Count || selected.Any(x => !keys.Any(key =>
            key.Id == x.Line.Id && key.MaterialId == x.Line.MaterialId &&
            key.SiteId == invoice.SiteId && key.WarehouseId == invoice.WarehouseId)))
            return (Conflict("Purchase changed. Reload the invoice before returning materials."), null, false);
        var balances = await stock.ReadBalancesAsync(invoice.SiteId is int sid ? [sid] : [], materialIds,
            cancellationToken, invoice.WarehouseId is int wid ? [wid] : []);
        foreach (var group in selected.GroupBy(x => x.Line.MaterialId))
            if (!balances.TryGetValue((invoice.SiteId, invoice.WarehouseId, group.Key), out var position) ||
                position.Quantity < group.Sum(x => x.Request.Quantity))
                return (Conflict("Insufficient stock at the original purchase location."), null, false);

        var entries = new List<PurchaseReturn>();
        var postedUtc = DateTime.UtcNow;
        foreach (var (request, line) in selected)
        {
            var remainingQty = line.Quantity - line.Returns.Sum(x => x.Quantity);
            if (request.Quantity > remainingQty)
                return (Conflict("Return quantity exceeds unreturned invoice quantity."), null, false);
            var remainingAmount = Money(line.Quantity * line.UnitPrice) - line.Returns.Sum(x => x.Amount);
            var returnAmount = request.Quantity == remainingQty ? remainingAmount :
                Math.Min(Money(request.Quantity * line.UnitPrice), remainingAmount);
            entries.Add(new PurchaseReturn
            {
                PurchaseInvoiceLineId = line.Id, Quantity = request.Quantity, Amount = returnAmount,
                Reason = reason, PostedUtc = postedUtc, PostedByUserId = userId.Value
            });
        }
        var invoiceAmount = invoice.Lines.Sum(x => Money(x.Quantity * x.UnitPrice));
        var previousReturns = invoice.Lines.Sum(x => x.Returns.Sum(r => r.Amount));
        var settled = invoice.Payments.Where(x => x.Reversal == null).Sum(x => x.Amount) + (invoice.Withholding?.Amount ?? 0m);
        if (invoiceAmount - previousReturns - entries.Sum(x => x.Amount) < settled)
            return (Conflict("Refund or supplier credit adjustment is required before returning paid stock."), null, false);

        entries[0].RequestId = requestId;
        db.PurchaseReturns.Add(entries[0]);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var entry in entries.Skip(1))
        {
            entry.VoucherId = entries[0].Id;
            db.PurchaseReturns.Add(entry);
        }
        await db.SaveChangesAsync(cancellationToken);
        var result = await ReadVoucher(entries[0].Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (null, result, false);
    }

    private Task<List<PurchaseReturn>> ReadVoucher(int id, CancellationToken cancellationToken) =>
        WithDetails(db.PurchaseReturns.AsNoTracking().Where(x => x.Id == id || x.VoucherId == id))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);

    private static PurchaseReturnVoucherResponse MapVoucher(List<PurchaseReturn> rows)
    {
        var first = Map(rows[0]);
        return new(first.Id, first.PurchaseInvoiceId, first.SupplierId, first.SupplierName, first.InvoiceNumber,
            first.SiteId, first.SiteName, first.WarehouseId, first.WarehouseName, first.Reason, first.PostedUtc,
            rows.Sum(x => x.Amount), rows.Select(Map).ToList());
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
