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
[Route("api/material-catalog")]
public sealed class MaterialCatalogController(ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet("classifications")]
    public async Task<ActionResult<PagedResult<MaterialClassificationResponse>>> Classifications(
        [FromQuery] string? level, [FromQuery] bool? active,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        if (page < 1 || pageSize is < 1 or > 100) return BadRequest("Invalid pagination.");
        var query = db.MaterialClassifications.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(level)) query = query.Where(x => x.Level == level);
        if (active.HasValue) query = query.Where(x => x.IsActive == active.Value);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(x => x.Level).ThenBy(x => x.Name)
            .ThenBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new MaterialClassificationResponse(
                x.Id, x.Code, x.Name, x.Level, x.ParentId, x.IsActive))
            .ToListAsync(ct);
        return Ok(new PagedResult<MaterialClassificationResponse>(rows, total, page, pageSize));
    }

    [HttpGet("classifications/{id:int}")]
    public async Task<ActionResult<MaterialClassificationResponse>> Classification(int id, CancellationToken ct)
    {
        var row = await db.MaterialClassifications.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return row is null ? NotFound() : Ok(Map(row));
    }

    [Authorize(Roles = "Admin,ProjectManager")]
    [HttpPost("classifications")]
    public async Task<ActionResult<MaterialClassificationResponse>> CreateClassification(
        MaterialClassificationRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await stock.LockAsync("SRMaterialCatalog", ct);
        if (string.IsNullOrWhiteSpace(request.Code))
            request.Code = await MasterCodes.NextAsync(db.MaterialClassifications.Select(x => x.Code), ct);
        if (!await ValidateClassification(request, null, ct)) return ValidationProblem(ModelState);
        var row = new MaterialClassification();
        Apply(row, request);
        db.MaterialClassifications.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (Duplicate(ex)) { return Conflict("Classification code already exists."); }
        await transaction.CommitAsync(ct);
        return CreatedAtAction(nameof(Classification), new { id = row.Id }, Map(row));
    }

    [Authorize(Roles = "Admin,ProjectManager")]
    [HttpPut("classifications/{id:int}")]
    public async Task<ActionResult<MaterialClassificationResponse>> UpdateClassification(
        int id, MaterialClassificationRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await stock.LockAsync("SRMaterialCatalog", ct);
        var row = await db.MaterialClassifications.FindAsync([id], ct);
        if (row is null) return NotFound();
        if (row.Level != request.Level || row.ParentId != request.ParentId)
            return Conflict("Cannot move a classification into another level or parent.");
        if (row.Level == "Category" && row.Name != request.Name.Trim()
            && await db.Materials.AnyAsync(x => x.ClassificationId == id, ct))
            return Conflict("Category is used by materials. Keep the name to preserve existing labels.");
        // Inactive records may be renamed without first reactivating their parent.
        // Reactivation is validated separately by the status endpoint.
        if (string.IsNullOrWhiteSpace(request.Code)) request.Code = row.Code;
        if (!await ValidateClassification(request, id, ct, allowInactiveParent: !row.IsActive))
            return ValidationProblem(ModelState);
        Apply(row, request);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (Duplicate(ex)) { return Conflict("Classification code already exists."); }
        await transaction.CommitAsync(ct);
        return Ok(Map(row));
    }

    [Authorize(Roles = "Admin,ProjectManager")]
    [HttpPatch("classifications/{id:int}/status")]
    public async Task<IActionResult> ClassificationStatus(int id, StatusRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await stock.LockAsync("SRMaterialCatalog", ct);
        var row = await db.MaterialClassifications.FindAsync([id], ct);
        if (row is null) return NotFound();
        if (!request.IsActive
            && (await db.MaterialClassifications.AnyAsync(x => x.ParentId == id && x.IsActive, ct)
                || await db.Materials.AnyAsync(x => x.ClassificationId == id && x.IsActive, ct)))
            return Conflict("Deactivate active child classifications or reclassify active materials first.");
        if (request.IsActive && row.ParentId is int parentId)
        {
            var parent = await db.MaterialClassifications.FindAsync([parentId], ct);
            if (parent is null || !parent.IsActive)
                return Conflict("Activate the parent classification first.");
        }
        row.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("units")]
    public async Task<ActionResult<PagedResult<MaterialUnitResponse>>> Units(
        [FromQuery] bool? active, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100, CancellationToken ct = default)
    {
        if (page < 1 || pageSize is < 1 or > 100) return BadRequest("Invalid pagination.");
        var query = db.MaterialUnits.AsNoTracking();
        if (active.HasValue) query = query.Where(x => x.IsActive == active.Value);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new MaterialUnitResponse(
                x.Id, x.Code, x.Name, x.Symbol, x.UnitType, x.IsActive))
            .ToListAsync(ct);
        return Ok(new PagedResult<MaterialUnitResponse>(rows, total, page, pageSize));
    }

    [HttpGet("units/{id:int}")]
    public async Task<ActionResult<MaterialUnitResponse>> Unit(int id, CancellationToken ct)
    {
        var row = await db.MaterialUnits.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return row is null ? NotFound() : Ok(Map(row));
    }

    [Authorize(Roles = "Admin,ProjectManager")]
    [HttpPost("units")]
    public async Task<ActionResult<MaterialUnitResponse>> CreateUnit(
        MaterialUnitRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await stock.LockAsync("SRMaterialCatalog", ct);
        if (string.IsNullOrWhiteSpace(request.Code))
            request.Code = await MasterCodes.NextAsync(db.MaterialUnits.Select(x => x.Code), ct);
        if (!await ValidateUnit(request, null, ct)) return ValidationProblem(ModelState);
        var row = new MaterialUnit();
        Apply(row, request);
        db.MaterialUnits.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (Duplicate(ex)) { return Conflict("Unit code already exists."); }
        await transaction.CommitAsync(ct);
        return CreatedAtAction(nameof(Unit), new { id = row.Id }, Map(row));
    }

    [Authorize(Roles = "Admin,ProjectManager")]
    [HttpPut("units/{id:int}")]
    public async Task<ActionResult<MaterialUnitResponse>> UpdateUnit(
        int id, MaterialUnitRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await stock.LockAsync("SRMaterialCatalog", ct);
        var row = await db.MaterialUnits.FindAsync([id], ct);
        if (row is null) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Code)) request.Code = row.Code;
        if ((row.Code != request.Code.Trim().ToUpperInvariant()
            || (long.TryParse(row.Code, out _) && row.Symbol != request.Symbol.Trim()))
            && await db.Materials.AnyAsync(x => x.UnitId == id, ct))
            return Conflict("Unit code or base symbol cannot change while used by materials.");
        if (!await ValidateUnit(request, id, ct)) return ValidationProblem(ModelState);
        Apply(row, request);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (Duplicate(ex)) { return Conflict("Unit code already exists."); }
        await transaction.CommitAsync(ct);
        return Ok(Map(row));
    }

    [Authorize(Roles = "Admin,ProjectManager")]
    [HttpPatch("units/{id:int}/status")]
    public async Task<IActionResult> UnitStatus(int id, StatusRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await stock.LockAsync("SRMaterialCatalog", ct);
        var row = await db.MaterialUnits.FindAsync([id], ct);
        if (row is null) return NotFound();
        if (!request.IsActive && await db.Materials.AnyAsync(x => x.UnitId == id && x.IsActive, ct))
            return Conflict("Unit is used by active materials.");
        row.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    private async Task<bool> ValidateClassification(
        MaterialClassificationRequest request, int? currentId, CancellationToken ct,
        bool allowInactiveParent = false)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            ModelState.AddModelError("code", "Code and name are required.");
        if (request.Level == "Group" && request.ParentId is not null)
            ModelState.AddModelError("parentId", "Group cannot have a parent.");
        if (request.Level is "Subgroup" or "Category")
        {
            var expected = request.Level == "Subgroup" ? "Group" : "Subgroup";
            var parent = await db.MaterialClassifications.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == request.ParentId, ct);
            if (parent?.Level != expected ||
                (!parent.IsActive && !allowInactiveParent))
                ModelState.AddModelError("parentId", "Select an active " + expected + " parent.");
        }
        if (await db.MaterialClassifications.AnyAsync(
            x => x.Id != currentId && (x.Code == code
                || (x.Level == request.Level && x.ParentId == request.ParentId
                    && x.Name.Trim().ToUpper() == name.ToUpperInvariant())), ct))
            ModelState.AddModelError("code", "Classification code or name already exists under this parent.");
        return ModelState.IsValid;
    }

    private async Task<bool> ValidateUnit(MaterialUnitRequest request, int? currentId, CancellationToken ct)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)
            || string.IsNullOrWhiteSpace(request.Symbol))
            ModelState.AddModelError("code", "Code, name and symbol are required.");
        if (await db.MaterialUnits.AnyAsync(x => x.Id != currentId
            && (x.Code == code || x.Name.Trim().ToUpper() == name.ToUpperInvariant()), ct))
            ModelState.AddModelError("code", "Unit code or name already exists.");
        return ModelState.IsValid;
    }

    private static bool Duplicate(DbUpdateException e) =>
        e.InnerException is SqlException { Number: 2601 or 2627 };
    private static void Apply(MaterialClassification row, MaterialClassificationRequest req)
    {
        row.Code = req.Code.Trim().ToUpperInvariant();
        row.Name = req.Name.Trim();
        row.Level = req.Level;
        row.ParentId = req.ParentId;
    }
    private static void Apply(MaterialUnit row, MaterialUnitRequest req)
    {
        row.Code = req.Code.Trim().ToUpperInvariant();
        row.Name = req.Name.Trim();
        row.Symbol = req.Symbol.Trim();
        row.UnitType = string.IsNullOrWhiteSpace(req.UnitType) ? "Other" : req.UnitType;
    }
    private static MaterialClassificationResponse Map(MaterialClassification x) =>
        new(x.Id, x.Code, x.Name, x.Level, x.ParentId, x.IsActive);
    private static MaterialUnitResponse Map(MaterialUnit x) =>
        new(x.Id, x.Code, x.Name, x.Symbol, x.UnitType, x.IsActive);
}
