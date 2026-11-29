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
[Route("api/material-transfers")]
public sealed class MaterialTransfersController(ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MaterialTransferResponse>>> List(
        [FromQuery] bool? pending, [FromQuery] int? materialId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || materialId is <= 0 ||
            (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid filter or pagination.");
        var query = db.MaterialTransfers.AsNoTracking();
        if (pending.HasValue) query = query.Where(x => (x.RemainingQuantity > 0) == pending.Value);
        if (materialId.HasValue) query = query.Where(x => x.MaterialId == materialId.Value);
        var total = await query.CountAsync(cancellationToken);
        var rows = await Details(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return Ok(new PagedResult<MaterialTransferResponse>(rows.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MaterialTransferResponse>> Get(int id, CancellationToken cancellationToken)
    {
        var item = await Details(db.MaterialTransfers.AsNoTracking()).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return item is null ? NotFound() : Ok(Map(item));
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost]
    public async Task<ActionResult<MaterialTransferResponse>> Dispatch(MaterialTransferRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty || !ValidQuantity(request.Quantity) ||
            !ValidLocation(request.FromSiteId, request.FromWarehouseId) ||
            !ValidLocation(request.ToSiteId, request.ToWarehouseId) ||
            (request.FromSiteId == request.ToSiteId && request.FromWarehouseId == request.ToWarehouseId))
            return BadRequest("Unique request ID, distinct locations and valid quantity are required.");
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync($"SRTransferRequest:{request.RequestId}", cancellationToken);
        var existing = await Details(db.MaterialTransfers.AsNoTracking())
            .FirstOrDefaultAsync(x => x.RequestId == request.RequestId, cancellationToken);
        if (existing is not null)
        {
            if (existing.FromSiteId != request.FromSiteId || existing.FromWarehouseId != request.FromWarehouseId ||
                existing.ToSiteId != request.ToSiteId || existing.ToWarehouseId != request.ToWarehouseId ||
                existing.MaterialId != request.MaterialId || existing.Quantity != request.Quantity ||
                existing.Remarks != (request.Remarks?.Trim() ?? ""))
                return Conflict("Request ID already belongs to a different dispatch.");
            return Ok(Map(existing));
        }

        var locations = new[] { (SiteId: request.FromSiteId, WarehouseId: request.FromWarehouseId),
            (SiteId: request.ToSiteId, WarehouseId: request.ToWarehouseId) };
        foreach (var location in locations.OrderBy(x => x.SiteId.HasValue ? 0 : 1).ThenBy(x => x.SiteId ?? x.WarehouseId))
            await stock.LockLocationAsync(location.SiteId, location.WarehouseId, request.MaterialId, cancellationToken);
        if (!await IsActive(request.FromSiteId, request.FromWarehouseId, cancellationToken) ||
            !await IsActive(request.ToSiteId, request.ToWarehouseId, cancellationToken))
            return Conflict("Both stock locations must exist and be active.");
        var material = await db.Materials.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.MaterialId, cancellationToken);
        if (material is null || !material.IsActive) return Conflict("Material must exist and be active.");
        var positions = await stock.ReadBalancesAsync(request.FromSiteId is int sid ? [sid] : [],
            [request.MaterialId], cancellationToken, request.FromWarehouseId is int wid ? [wid] : []);
        if (!positions.TryGetValue((request.FromSiteId, request.FromWarehouseId, request.MaterialId), out var position) ||
            position.Quantity < request.Quantity || position.Value < 0)
            return Conflict("Insufficient available stock or invalid inventory valuation.");
        var value = StockPostingService.Money(position.Value * request.Quantity / position.Quantity);
        var item = new MaterialTransfer
        {
            RequestId = request.RequestId, FromSiteId = request.FromSiteId, FromWarehouseId = request.FromWarehouseId,
            ToSiteId = request.ToSiteId, ToWarehouseId = request.ToWarehouseId, MaterialId = request.MaterialId,
            Unit = material.Unit, Quantity = request.Quantity, Value = value,
            RemainingQuantity = request.Quantity, RemainingValue = value, Remarks = request.Remarks?.Trim() ?? "",
            DispatchedUtc = DateTime.UtcNow, DispatchedByUserId = userId.Value
        };
        db.MaterialTransfers.Add(item);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var saved = await Details(db.MaterialTransfers.AsNoTracking()).SingleAsync(x => x.Id == item.Id, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = item.Id }, Map(saved));
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("{id:int}/receive")]
    public Task<ActionResult<MaterialTransferResponse>> Receive(int id, MaterialTransferReceiptRequest request, CancellationToken cancellationToken) =>
        PostEvent(id, request.RequestId, request.Quantity, "Received", request.Remarks?.Trim() ?? "", cancellationToken);

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("{id:int}/resolve-loss")]
    public Task<ActionResult<MaterialTransferResponse>> ResolveLoss(int id, MaterialTransferLossRequest request, CancellationToken cancellationToken)
    {
        if (request.Kind is not ("Shortage" or "Damage") || string.IsNullOrWhiteSpace(request.Remarks))
            return Task.FromResult<ActionResult<MaterialTransferResponse>>(BadRequest("Shortage or damage and a reason are required."));
        return PostEvent(id, request.RequestId, request.Quantity, request.Kind, request.Remarks.Trim(), cancellationToken);
    }

    private async Task<ActionResult<MaterialTransferResponse>> PostEvent(int id, Guid requestId, decimal quantity,
        string kind, string remarks, CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty || !ValidQuantity(quantity)) return BadRequest("Unique request ID and valid quantity are required.");
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync($"SRTransferEventRequest:{requestId}", cancellationToken);
        await stock.LockAsync($"SRTransfer:{id}", cancellationToken);
        var item = await Details(db.MaterialTransfers).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (item is null) return NotFound();
        var prior = await db.MaterialTransferEvents.AsNoTracking().FirstOrDefaultAsync(x => x.RequestId == requestId, cancellationToken);
        if (prior is not null)
        {
            if (prior.TransferId != id || prior.Kind != kind || prior.Quantity != quantity || prior.Remarks != remarks)
                return Conflict("Request ID already belongs to a different transfer event.");
            return Ok(Map(item));
        }
        if (quantity > item.RemainingQuantity) return Conflict("Quantity exceeds in-transit stock.");
        if (kind == "Received")
        {
            await stock.LockLocationAsync(item.ToSiteId, item.ToWarehouseId, item.MaterialId, cancellationToken);
            if (!await IsActive(item.ToSiteId, item.ToWarehouseId, cancellationToken))
                return Conflict("Destination must be active.");
            if (item.Material.Unit != item.Unit) return Conflict("Material unit has changed.");
        }

        // Allocate against the original amount. The final event receives the exact residual,
        // so arbitrary partial quantities cannot create or destroy inventory cents.
        var cumulative = item.Quantity - item.RemainingQuantity + quantity;
        var assigned = item.Value - item.RemainingValue;
        var value = quantity == item.RemainingQuantity ? item.RemainingValue :
            StockPostingService.Money(item.Value * cumulative / item.Quantity) - assigned;
        var entry = new MaterialTransferEvent
        {
            TransferId = item.Id, RequestId = requestId, Kind = kind, Quantity = quantity, Value = value,
            Remarks = remarks, PostedUtc = DateTime.UtcNow, PostedByUserId = userId.Value
        };
        item.RemainingQuantity -= quantity;
        item.RemainingValue -= value;
        item.Events.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(Map(item));
    }

    private static bool ValidLocation(int? siteId, int? warehouseId) =>
        (siteId is > 0 && warehouseId is null) || (warehouseId is > 0 && siteId is null);
    private static bool ValidQuantity(decimal quantity) => quantity > 0 && quantity <= 1000000 &&
        decimal.Round(quantity, 3) == quantity;
    private Task<bool> IsActive(int? siteId, int? warehouseId, CancellationToken cancellationToken) =>
        siteId is int sid ? db.Sites.AnyAsync(x => x.Id == sid && x.IsActive && x.Project.IsActive, cancellationToken) :
            db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken);

    private static IQueryable<MaterialTransfer> Details(IQueryable<MaterialTransfer> query) =>
        query.Include(x => x.FromSite).ThenInclude(x => x!.Project)
            .Include(x => x.ToSite).ThenInclude(x => x!.Project)
            .Include(x => x.FromWarehouse).Include(x => x.ToWarehouse)
            .Include(x => x.Material).Include(x => x.Events).AsSplitQuery();

    private static string Location(Site? site, Warehouse? warehouse) => site is not null
        ? $"{site.Project.Name} / {site.Name}" : $"Warehouse / {warehouse!.Name}";
    private static MaterialTransferResponse Map(MaterialTransfer item)
    {
        var received = item.Events.Where(x => x.Kind == "Received").Sum(x => x.Quantity);
        var lost = item.Events.Where(x => x.Kind != "Received").Sum(x => x.Quantity);
        var status = item.RemainingQuantity == 0 ? (lost > 0 ? "Resolved" : "Received") :
            (received + lost > 0 ? "PartiallyReceived" : "InTransit");
        return new(item.Id, item.FromSiteId, item.FromWarehouseId, item.ToSiteId, item.ToWarehouseId,
            Location(item.FromSite, item.FromWarehouse), Location(item.ToSite, item.ToWarehouse),
            item.MaterialId, item.Material.Name, item.Unit, item.Quantity, item.Value, received, lost,
            item.RemainingQuantity, item.RemainingValue, status, item.Remarks, item.DispatchedUtc,
            item.DispatchedByUserId, item.Events.OrderBy(x => x.Id).Select(x => new MaterialTransferEventResponse(
                x.Id, x.Kind, x.Quantity, x.Value, x.Remarks, x.PostedUtc, x.PostedByUserId)).ToList());
    }
}
