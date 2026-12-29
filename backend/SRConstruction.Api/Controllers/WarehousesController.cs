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

[Authorize]
[ApiController]
[Route("api/warehouses")]
public sealed class WarehousesController(ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<WarehouseResponse>>> List(
        [FromQuery] string? search, [FromQuery] bool? active,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid pagination.");
        var query = db.Warehouses.AsNoTracking();
        if (active.HasValue) query = query.Where(x => x.IsActive == active.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.Name.Contains(term) || x.Location.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new WarehouseResponse(x.Id, x.Code, x.Name, x.Location, x.SupervisorName, x.IsActive))
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<WarehouseResponse>(items, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<WarehouseResponse>> Get(int id, CancellationToken cancellationToken)
    {
        var item = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return item is null ? NotFound() : Ok(Map(item));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost]
    public async Task<ActionResult<WarehouseResponse>> Create(WarehouseRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync("SRMasterWarehouse", cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Code))
            request.Code = await MasterCodes.NextAsync(db.Warehouses.Select(x => x.Code), cancellationToken);
        var item = new Warehouse();
        Apply(item, request);
        if (await db.Warehouses.AnyAsync(x => x.Code == item.Code, cancellationToken))
            return Conflict("Warehouse code already exists.");
        var normalizedName = item.Name.Trim().ToUpperInvariant();
        if (await db.Warehouses.AnyAsync(x => x.Name.Trim().ToUpper() == normalizedName, cancellationToken))
            return Conflict("Warehouse name already exists.");

        db.Warehouses.Add(item);
        if (!await SaveAsync(cancellationToken)) return Conflict("Warehouse code already exists.");
        await transaction.CommitAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = item.Id }, Map(item));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<WarehouseResponse>> Update(int id, WarehouseRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync("SRMasterWarehouse", cancellationToken);
        var item = await db.Warehouses.FindAsync([id], cancellationToken);
        if (item is null) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Code)) request.Code = item.Code;
        Apply(item, request);
        if (await db.Warehouses.AnyAsync(x => x.Id != id && x.Code == item.Code, cancellationToken))
            return Conflict("Warehouse code already exists.");
        var normalizedName = item.Name.Trim().ToUpperInvariant();
        if (await db.Warehouses.AnyAsync(x => x.Id != id && x.Name.Trim().ToUpper() == normalizedName, cancellationToken))
            return Conflict("Warehouse name already exists.");

        if (!await SaveAsync(cancellationToken)) return Conflict("Warehouse code already exists.");
        await transaction.CommitAsync(cancellationToken);
        return Ok(Map(item));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(int id, StatusRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var item = await db.Warehouses.FindAsync([id], cancellationToken);
        if (item is null) return NotFound();
        if (!request.IsActive && item.IsActive)
        {
            var balances = await stock.ReadBalancesAsync([], null, cancellationToken, [id]);
            if (balances.Values.Any(x => x.Quantity != 0) || await stock.HasPendingTransferAsync(null, id, cancellationToken))
                return Conflict("Warehouse has remaining material stock or pending transfers.");
            if (await db.PurchaseInvoices.AnyAsync(x => x.WarehouseId == id && x.Receipt == null && x.CancelledUtc == null, cancellationToken))
                return Conflict("Receive pending purchase invoices before deactivating the warehouse.");
        }
        item.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private static void Apply(Warehouse item, WarehouseRequest request)
    {
        item.Code = request.Code.Trim().ToUpperInvariant();
        item.Name = request.Name.Trim();
        item.Location = request.Location?.Trim() ?? "";
        item.SupervisorName = request.SupervisorName?.Trim() ?? "";
    }

    private static WarehouseResponse Map(Warehouse item) => new(item.Id, item.Code,
        item.Name, item.Location, item.SupervisorName, item.IsActive);

    private async Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
        try { await db.SaveChangesAsync(cancellationToken); return true; }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        { return false; }
    }
}
