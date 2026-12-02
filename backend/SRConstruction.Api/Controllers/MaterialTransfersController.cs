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

    [HttpGet("register")]
    public async Task<ActionResult<PagedResult<MaterialTransferRegisterResponse>>> Register(
        [FromQuery] bool? pending, [FromQuery] int? materialId, [FromQuery] int? projectId,
        [FromQuery] int? fromSiteId, [FromQuery] int? fromWarehouseId,
        [FromQuery] int? toSiteId, [FromQuery] int? toWarehouseId,
        [FromQuery] string? search, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || materialId is <= 0 ||
            (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid filter or pagination.");
        if (projectId is <= 0 || fromSiteId is <= 0 || fromWarehouseId is <= 0 ||
            toSiteId is <= 0 || toWarehouseId is <= 0 ||
            (fromSiteId.HasValue && fromWarehouseId.HasValue) ||
            (toSiteId.HasValue && toWarehouseId.HasValue))
            return BadRequest("Invalid transfer location filters.");
        // Page representative lines, not individual materials. Legacy IDs and
        // voucher IDs belong to different namespaces and must never be merged.
        var all = db.MaterialTransfers.AsNoTracking();
        var roots = all.Where(x => x.VoucherId == null ||
            !all.Any(y => y.VoucherId == x.VoucherId && y.Id < x.Id));
        if (pending.HasValue)
            roots = roots.Where(x => (x.VoucherId == null ? x.RemainingQuantity > 0 :
                all.Any(y => y.VoucherId == x.VoucherId && y.RemainingQuantity > 0)) == pending.Value);
        if (materialId.HasValue)
            roots = roots.Where(x => x.VoucherId == null ? x.MaterialId == materialId :
                all.Any(y => y.VoucherId == x.VoucherId && y.MaterialId == materialId));
        if (fromSiteId.HasValue) roots = roots.Where(x => x.FromSiteId == fromSiteId);
        if (fromWarehouseId.HasValue) roots = roots.Where(x => x.FromWarehouseId == fromWarehouseId);
        if (toSiteId.HasValue) roots = roots.Where(x => x.ToSiteId == toSiteId);
        if (toWarehouseId.HasValue) roots = roots.Where(x => x.ToWarehouseId == toWarehouseId);
        if (projectId.HasValue) roots = roots.Where(x =>
            (x.FromSite != null && x.FromSite.ProjectId == projectId.Value) ||
            (x.ToSite != null && x.ToSite.ProjectId == projectId.Value));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            if (term.StartsWith("MV-", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(term[3..], out var voucherNumber) && voucherNumber > 0)
                roots = roots.Where(x => x.VoucherId == voucherNumber);
            else if (term.StartsWith("MT-", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(term[3..], out var transferNumber) && transferNumber > 0)
                roots = roots.Where(x => x.VoucherId == null && x.Id == transferNumber);
            else
                roots = roots.Where(x => x.VoucherId == null
                    ? x.Material.Name.Contains(term) || x.Material.Code.Contains(term)
                    : all.Any(y => y.VoucherId == x.VoucherId &&
                        (y.Material.Name.Contains(term) || y.Material.Code.Contains(term))));
        }
        var total = await roots.CountAsync(cancellationToken);
        var selected = await roots.OrderByDescending(x => x.Id).Skip((page - 1) * pageSize)
            .Take(pageSize).Select(x => new { x.Id, x.VoucherId }).ToListAsync(cancellationToken);
        var vouchers = selected.Where(x => x.VoucherId.HasValue).Select(x => x.VoucherId!.Value).ToArray();
        var legacy = selected.Where(x => !x.VoucherId.HasValue).Select(x => x.Id).ToArray();
        var rows = await Details(all.Where(x => (x.VoucherId.HasValue && vouchers.Contains(x.VoucherId.Value)) ||
            (!x.VoucherId.HasValue && legacy.Contains(x.Id)))).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var grouped = rows.ToLookup(x => (Id: x.VoucherId ?? x.Id, Grouped: x.VoucherId.HasValue));
        var records = selected.Select(x => new MaterialTransferRegisterResponse(x.VoucherId ?? x.Id, x.VoucherId,
            grouped[(x.VoucherId ?? x.Id, x.VoucherId.HasValue)].Select(Map).ToList())).ToList();
        return Ok(new PagedResult<MaterialTransferRegisterResponse>(records, total, page, pageSize));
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
        var result = await DispatchCore(new MaterialTransferVoucherRequest
        {
            RequestId = request.RequestId, FromSiteId = request.FromSiteId, FromWarehouseId = request.FromWarehouseId,
            ToSiteId = request.ToSiteId, ToWarehouseId = request.ToWarehouseId, Remarks = request.Remarks,
            Lines = [new MaterialTransferLineRequest { MaterialId = request.MaterialId, Quantity = request.Quantity }]
        }, false, cancellationToken);
        if (result.Error is not null) return result.Error;
        var row = Map(result.Lines!.Single());
        return result.Created ? CreatedAtAction(nameof(Get), new { id = row.Id }, row) : Ok(row);
    }

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("vouchers")]
    public async Task<ActionResult<MaterialTransferVoucherResponse>> DispatchVoucher(
        MaterialTransferVoucherRequest request, CancellationToken cancellationToken)
    {
        var result = await DispatchCore(request, true, cancellationToken);
        if (result.Error is not null) return result.Error;
        var lines = result.Lines!;
        var response = new MaterialTransferVoucherResponse(lines[0].VoucherId!.Value, lines.Select(Map).ToList());
        return result.Created ? CreatedAtAction(nameof(GetVoucher), new { id = response.Id }, response) : Ok(response);
    }

    [HttpGet("vouchers/{id:int}")]
    public async Task<ActionResult<MaterialTransferVoucherResponse>> GetVoucher(int id, CancellationToken cancellationToken)
    {
        var rows = await Details(db.MaterialTransfers.AsNoTracking().Where(x => x.VoucherId == id))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
        return rows.Count == 0 ? NotFound() : Ok(new MaterialTransferVoucherResponse(id, rows.Select(Map).ToList()));
    }

    private async Task<(ActionResult? Error, List<MaterialTransfer>? Lines, bool Created)> DispatchCore(
        MaterialTransferVoucherRequest request, bool grouped, CancellationToken cancellationToken)
    {
        if (request.RequestId == Guid.Empty || request.Lines is null || request.Lines.Count is < 1 or > 100 ||
            request.Lines.Any(x => x is null || x.MaterialId <= 0 || !ValidQuantity(x.Quantity)) ||
            request.Lines.Select(x => x.MaterialId).Distinct().Count() != request.Lines.Count ||
            !ValidLocation(request.FromSiteId, request.FromWarehouseId) ||
            !ValidLocation(request.ToSiteId, request.ToWarehouseId) ||
            (request.FromSiteId == request.ToSiteId && request.FromWarehouseId == request.ToWarehouseId))
            return (BadRequest("Unique request ID, distinct locations and unique valid material lines are required."), null, false);
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return (Unauthorized(), null, false);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync($"SRTransferRequest:{request.RequestId}", cancellationToken);
        // Acquire stock locks before request lookups: SERIALIZABLE lookups retain
        // key-range locks that otherwise can block a competing dispatch's insert.
        var locations = new[] { (SiteId: request.FromSiteId, WarehouseId: request.FromWarehouseId),
            (SiteId: request.ToSiteId, WarehouseId: request.ToWarehouseId) };
        var materialIds = request.Lines.Select(x => x.MaterialId).OrderBy(x => x).ToArray();
        // All posting operations acquire material locks in ascending material order.
        foreach (var materialId in materialIds)
            foreach (var location in locations.OrderBy(x => x.SiteId.HasValue ? 0 : 1).ThenBy(x => x.SiteId ?? x.WarehouseId))
                await stock.LockLocationAsync(location.SiteId, location.WarehouseId, materialId, cancellationToken);
        var voucher = await db.MaterialTransferVouchers.AsNoTracking()
            .SingleOrDefaultAsync(x => x.RequestId == request.RequestId, cancellationToken);
        var existing = await Details(db.MaterialTransfers.AsNoTracking().Where(x =>
            voucher != null ? x.VoucherId == voucher.Id : x.RequestId == request.RequestId))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var remarks = request.Remarks?.Trim() ?? "";
        if (existing.Count > 0)
        {
            if (grouped != (voucher != null) || existing.Count != request.Lines.Count ||
                existing.Any(x => x.FromSiteId != request.FromSiteId || x.FromWarehouseId != request.FromWarehouseId ||
                    x.ToSiteId != request.ToSiteId || x.ToWarehouseId != request.ToWarehouseId || x.Remarks != remarks ||
                    !request.Lines.Any(line => line.MaterialId == x.MaterialId && line.Quantity == x.Quantity)))
                return (Conflict("Request ID already belongs to a different dispatch."), null, false);
            return (null, existing, false);
        }

        if (!await IsActive(request.FromSiteId, request.FromWarehouseId, cancellationToken) ||
            !await IsActive(request.ToSiteId, request.ToWarehouseId, cancellationToken))
            return (Conflict("Both stock locations must exist and be active."), null, false);
        var materials = await db.Materials.AsNoTracking().Where(x => materialIds.Contains(x.Id) && x.IsActive)
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        if (materials.Count != materialIds.Length) return (Conflict("All materials must exist and be active."), null, false);
        var positions = await stock.ReadBalancesAsync(request.FromSiteId is int sid ? [sid] : [],
            materialIds, cancellationToken, request.FromWarehouseId is int wid ? [wid] : []);
        var header = grouped ? new MaterialTransferVoucher { RequestId = request.RequestId } : null;
        var rows = new List<MaterialTransfer>();
        var postedUtc = DateTime.UtcNow;
        foreach (var line in request.Lines)
        {
            if (!positions.TryGetValue((request.FromSiteId, request.FromWarehouseId, line.MaterialId), out var position) ||
                position.Quantity < line.Quantity || position.Value < 0)
                return (Conflict($"Insufficient available stock or invalid valuation for {materials[line.MaterialId].Name}."), null, false);
            var value = position.CostOf(line.Quantity);
            rows.Add(new MaterialTransfer
            {
                RequestId = rows.Count == 0 ? request.RequestId : Guid.NewGuid(),
                Voucher = header, FromSiteId = request.FromSiteId, FromWarehouseId = request.FromWarehouseId,
                ToSiteId = request.ToSiteId, ToWarehouseId = request.ToWarehouseId, MaterialId = line.MaterialId,
                Unit = materials[line.MaterialId].Unit, Quantity = line.Quantity, Value = value,
                RemainingQuantity = line.Quantity, RemainingValue = value, Remarks = remarks,
                DispatchedUtc = postedUtc, DispatchedByUserId = userId.Value
            });
        }
        db.MaterialTransfers.AddRange(rows);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var ids = rows.Select(x => x.Id).ToArray();
        var saved = await Details(db.MaterialTransfers.AsNoTracking().Where(x => ids.Contains(x.Id)))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
        return (null, saved, true);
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

    [Authorize(Roles = UserRoles.StockEditors)]
    [HttpPost("vouchers/{id:int}/receive")]
    public async Task<ActionResult<MaterialTransferVoucherResponse>> ReceiveVoucher(
        int id, MaterialTransferVoucherReceiptRequest request, CancellationToken cancellationToken)
    {
        if (id <= 0 || request.Lines is null || request.Lines.Any(x => x is null))
            return BadRequest("Valid voucher and receipt lines are required.");
        var result = await PostEvents(request.Lines.Select(x =>
            new EventCommand(x.TransferId, x.RequestId, x.Quantity, "Received", x.Remarks?.Trim() ?? "")).ToList(),
            id, cancellationToken);
        if (result.Error is not null) return result.Error;
        return await GetVoucher(id, cancellationToken);
    }

    private sealed record EventCommand(int TransferId, Guid RequestId, decimal Quantity, string Kind, string Remarks);

    private async Task<ActionResult<MaterialTransferResponse>> PostEvent(int id, Guid requestId, decimal quantity,
        string kind, string remarks, CancellationToken cancellationToken)
    {
        var result = await PostEvents([new EventCommand(id, requestId, quantity, kind, remarks)], null, cancellationToken);
        if (result.Error is not null) return result.Error;
        return Ok(Map(result.Rows!.Single()));
    }

    private async Task<(ActionResult? Error, List<MaterialTransfer>? Rows)> PostEvents(
        List<EventCommand> commands, int? voucherId, CancellationToken cancellationToken)
    {
        if (commands.Count is < 1 or > 100 ||
            commands.Any(x => x.TransferId <= 0 || x.RequestId == Guid.Empty || !ValidQuantity(x.Quantity)) ||
            commands.Select(x => x.TransferId).Distinct().Count() != commands.Count ||
            commands.Select(x => x.RequestId).Distinct().Count() != commands.Count)
            return (BadRequest("Unique receipt lines, request IDs and valid quantities are required."), null);
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return (Unauthorized(), null);

        var ids = commands.Select(x => x.TransferId).OrderBy(x => x).ToArray();
        // Dispatch coordinates are immutable. Discover them before the serializable transaction.
        var keys = await db.MaterialTransfers.AsNoTracking().Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.MaterialId, x.FromSiteId, x.FromWarehouseId, x.ToSiteId, x.ToWarehouseId })
            .ToListAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        foreach (var requestId in commands.Select(x => x.RequestId).OrderBy(x => x))
            await stock.LockAsync($"SRTransferEventRequest:{requestId}", cancellationToken);
        foreach (var id in ids)
            await stock.LockAsync($"SRTransfer:{id}", cancellationToken);
        // Both sides read the transfer row during stock reconciliation, even for loss events.
        var locations = keys.SelectMany(x => new[] {
            (x.MaterialId, SiteId: x.FromSiteId, WarehouseId: x.FromWarehouseId),
            (x.MaterialId, SiteId: x.ToSiteId, WarehouseId: x.ToWarehouseId) }).Distinct();
        foreach (var location in locations.OrderBy(x => x.MaterialId)
            .ThenBy(x => x.SiteId.HasValue ? 0 : 1).ThenBy(x => x.SiteId ?? x.WarehouseId))
            await stock.LockLocationAsync(location.SiteId, location.WarehouseId, location.MaterialId, cancellationToken);

        var rows = await Details(db.MaterialTransfers.Where(x => ids.Contains(x.Id)))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
        if (rows.Count != ids.Length) return (NotFound(), null);
        if (keys.Count != rows.Count || rows.Any(row => !keys.Any(key => key.Id == row.Id &&
            key.MaterialId == row.MaterialId && key.FromSiteId == row.FromSiteId &&
            key.FromWarehouseId == row.FromWarehouseId && key.ToSiteId == row.ToSiteId &&
            key.ToWarehouseId == row.ToWarehouseId)))
            return (Conflict("Transfer changed. Reload before posting."), null);
        if (voucherId.HasValue && rows.Any(x => x.VoucherId != voucherId.Value))
            return (Conflict("All receipt lines must belong to the selected voucher."), null);

        var requestIds = commands.Select(x => x.RequestId).ToArray();
        var prior = await db.MaterialTransferEvents.AsNoTracking()
            .Where(x => requestIds.Contains(x.RequestId)).ToDictionaryAsync(x => x.RequestId, cancellationToken);
        if (prior.Count > 0)
        {
            if (prior.Count != commands.Count || commands.Any(x =>
                !prior.TryGetValue(x.RequestId, out var entry) || entry.TransferId != x.TransferId ||
                entry.Kind != x.Kind || entry.Quantity != x.Quantity || entry.Remarks != x.Remarks))
                return (Conflict("Receipt request IDs already belong to different or partially posted operations."), null);
            return (null, rows);
        }

        var byId = commands.ToDictionary(x => x.TransferId);
        // Validate every line before changing any tracked balance.
        foreach (var item in rows)
        {
            var command = byId[item.Id];
            if (command.Quantity > item.RemainingQuantity)
                return (Conflict($"Quantity exceeds in-transit stock for {item.Material.Name}."), null);
            if (command.Kind == "Received")
            {
                if (!await IsActive(item.ToSiteId, item.ToWarehouseId, cancellationToken))
                    return (Conflict("Destination must be active."), null);
                if (!string.Equals(item.Material.Unit, item.Unit, StringComparison.OrdinalIgnoreCase))
                    return (Conflict($"Material unit has changed for {item.Material.Name}."), null);
            }
        }

        var postedUtc = DateTime.UtcNow;
        foreach (var item in rows)
        {
            var command = byId[item.Id];
            var cumulative = item.Quantity - item.RemainingQuantity + command.Quantity;
            var assigned = item.Value - item.RemainingValue;
            var value = command.Quantity == item.RemainingQuantity ? item.RemainingValue :
                StockPostingService.Money(item.Value * cumulative / item.Quantity) - assigned;
            item.RemainingQuantity -= command.Quantity;
            item.RemainingValue -= value;
            item.Events.Add(new MaterialTransferEvent
            {
                TransferId = item.Id, RequestId = command.RequestId, Kind = command.Kind,
                Quantity = command.Quantity, Value = value, Remarks = command.Remarks,
                PostedUtc = postedUtc, PostedByUserId = userId.Value
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (null, rows);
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
                x.Id, x.Kind, x.Quantity, x.Value, x.Remarks, x.PostedUtc, x.PostedByUserId)).ToList(), item.VoucherId);
    }
}
