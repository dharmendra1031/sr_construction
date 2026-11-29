using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/purchase-history")]
public sealed class PurchaseHistoryController(ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<PurchaseHistoryResponse>>> List(
        [FromQuery] int? supplierId, [FromQuery] int? projectId,
        [FromQuery] int? siteId, [FromQuery] int? materialId, [FromQuery] int? warehouseId,
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
        [FromQuery] string? search, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 ||
            supplierId is <= 0 || projectId is <= 0 ||
            siteId is <= 0 || materialId is <= 0 || warehouseId is <= 0 ||
            (warehouseId.HasValue && (siteId.HasValue || projectId.HasValue)) ||
            (fromDate.HasValue && toDate.HasValue && fromDate > toDate))
            return BadRequest("Invalid history filter or pagination.");

        // A purchase enters history only when the goods receipt is posted.
        var query = db.PurchaseInvoiceLines.AsNoTracking()
            .Where(x => x.PurchaseInvoice.Receipt != null);

        if (supplierId.HasValue)
            query = query.Where(x => x.PurchaseInvoice.SupplierId == supplierId.Value);
        if (projectId.HasValue)
            query = query.Where(x => x.PurchaseInvoice.Site != null && x.PurchaseInvoice.Site.ProjectId == projectId.Value);
        if (siteId.HasValue)
            query = query.Where(x => x.PurchaseInvoice.SiteId == siteId.Value);
        if (warehouseId.HasValue) query = query.Where(x => x.PurchaseInvoice.WarehouseId == warehouseId.Value);
        if (materialId.HasValue)
            query = query.Where(x => x.MaterialId == materialId.Value);
        if (fromDate.HasValue)
            query = query.Where(x => x.PurchaseInvoice.InvoiceDate >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(x => x.PurchaseInvoice.InvoiceDate <= toDate.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.PurchaseInvoice.InvoiceNumber.Contains(term) ||
                x.PurchaseInvoice.Supplier.Name.Contains(term) ||
                x.Material.Code.Contains(term) || x.Material.Name.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var lines = await query
            .Include(x => x.PurchaseInvoice).ThenInclude(x => x.Receipt)
            .Include(x => x.PurchaseInvoice).ThenInclude(x => x.Supplier)
            .Include(x => x.PurchaseInvoice).ThenInclude(x => x.Site)
                .ThenInclude(x => x!.Project)
            .Include(x => x.PurchaseInvoice).ThenInclude(x => x.Warehouse)
            .Include(x => x.Material)
            .Include(x => x.Returns)
            .OrderByDescending(x => x.PurchaseInvoice.InvoiceDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<PurchaseHistoryResponse>(
            lines.Select(Map).ToList(), total, page, pageSize));
    }

    private static PurchaseHistoryResponse Map(PurchaseInvoiceLine line)
    {
        var invoice = line.PurchaseInvoice;
        var gross = decimal.Round(line.Quantity * line.UnitPrice, 2,
            MidpointRounding.AwayFromZero);
        var returned = line.Returns.Sum(x => x.Amount);

        return new PurchaseHistoryResponse(
            line.Id, invoice.Id, invoice.InvoiceNumber, invoice.InvoiceDate,
            invoice.Receipt!.ReceivedUtc,
            invoice.SupplierId, invoice.Supplier.Name,
            invoice.SiteId, invoice.Site?.Name, invoice.Site?.ProjectId,
            invoice.Site?.Project.Name,
            line.MaterialId, line.Material.Code, line.Material.Name,
            line.Unit, line.Quantity,
            line.Returns.Sum(x => x.Quantity),
            line.Quantity - line.Returns.Sum(x => x.Quantity),
            line.UnitPrice, gross, returned, gross - returned, invoice.WarehouseId, invoice.Warehouse?.Name);
    }
}
