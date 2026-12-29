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
[Route("api/materials")]
public sealed class MaterialsController(ConstructionDbContext db, StockPostingService stock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MaterialResponse>>> List(
        [FromQuery] string? search, [FromQuery] string? category,
        [FromQuery] bool? active, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Page must be positive and pageSize must be between 1 and 100.");

        var query = db.Materials.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.Name.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var selectedCategory = category.Trim();
            query = query.Where(x => x.Category == selectedCategory);
        }

        if (active.HasValue)
            query = query.Where(x => x.IsActive == active.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new MaterialResponse(x.Id, x.Code, x.Name, x.Category,
                x.Unit, x.StandardRate, x.ReorderLevel, x.IsActive,
                x.ClassificationId, x.UnitId))
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<MaterialResponse>(items, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MaterialResponse>> Get(int id, CancellationToken cancellationToken)
    {
        var material = await db.Materials.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new MaterialResponse(x.Id, x.Code, x.Name, x.Category,
                x.Unit, x.StandardRate, x.ReorderLevel, x.IsActive,
                x.ClassificationId, x.UnitId))
            .FirstOrDefaultAsync(cancellationToken);

        return material is null ? NotFound() : Ok(material);
    }

    [Authorize(Roles = UserRoles.MaterialEditors)]
[HttpPost]
    public async Task<ActionResult<MaterialResponse>> Create(
        MaterialRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync("SRMaterialCatalog", cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Code) && string.IsNullOrWhiteSpace(request.Name))
            ModelState.AddModelError(nameof(request.Name), "Material name is required.");
        if (!ValidateText(request) || !await ValidateCatalogAsync(request, cancellationToken))
            return ValidationProblem(ModelState);

        if (string.IsNullOrWhiteSpace(request.Code))
            request.Code = await MasterCodes.NextAsync(db.Materials.Select(x => x.Code), cancellationToken);
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Materials.AnyAsync(x => x.Code == code, cancellationToken))
            return Conflict("Material code already exists.");

        var normalizedName = (string.IsNullOrWhiteSpace(request.Name) ? code : request.Name.Trim()).ToUpperInvariant();
        var category = request.Category.Trim().ToUpperInvariant();
        var unit = request.Unit.Trim().ToUpperInvariant();
        if (await db.Materials.AnyAsync(x => x.Name.Trim().ToUpper() == normalizedName
            && (request.ClassificationId != null && x.ClassificationId != null
                ? x.ClassificationId == request.ClassificationId : x.Category.Trim().ToUpper() == category)
            && (request.UnitId != null && x.UnitId != null
                ? x.UnitId == request.UnitId : x.Unit.Trim().ToUpper() == unit), cancellationToken))
            return Conflict("Material name already exists with this category and unit.");

        var material = new Material();
        Apply(material, request);
        db.Materials.Add(material);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            return Conflict("Material code already exists.");
        }

        await transaction.CommitAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = material.Id }, Map(material));
    }

    [Authorize(Roles = UserRoles.MaterialEditors)]
[HttpPut("{id:int}")]
    public async Task<ActionResult<MaterialResponse>> Update(
        int id, MaterialRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync("SRMaterialCatalog", cancellationToken);
        if (!ValidateText(request) || !await ValidateCatalogAsync(request, cancellationToken))
            return ValidationProblem(ModelState);

        var material = await db.Materials.FindAsync([id], cancellationToken);
        if (material is null)
            return NotFound();

        // Preserve existing managed mappings; unmapped legacy records remain supported.
        if ((material.ClassificationId.HasValue || material.UnitId.HasValue) &&
            (request.ClassificationId is null || request.UnitId is null))
            return Conflict("Existing category and unit mappings cannot be removed.");

        if (string.IsNullOrWhiteSpace(request.Code)) request.Code = material.Code;
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Materials.AnyAsync(x => x.Id != id && x.Code == code, cancellationToken))
            return Conflict("Material code already exists.");

        var normalizedName = (string.IsNullOrWhiteSpace(request.Name) ? code : request.Name.Trim()).ToUpperInvariant();
        var category = request.Category.Trim().ToUpperInvariant();
        var unit = request.Unit.Trim().ToUpperInvariant();
        if (await db.Materials.AnyAsync(x => x.Id != id && x.Name.Trim().ToUpper() == normalizedName
            && (request.ClassificationId != null && x.ClassificationId != null
                ? x.ClassificationId == request.ClassificationId : x.Category.Trim().ToUpper() == category)
            && (request.UnitId != null && x.UnitId != null
                ? x.UnitId == request.UnitId : x.Unit.Trim().ToUpper() == unit), cancellationToken))
            return Conflict("Material name already exists with this category and unit.");

        if (!string.Equals(material.Unit, request.Unit.Trim(),
                StringComparison.OrdinalIgnoreCase) &&
            (await db.OpeningStockEntries.AnyAsync(
                x => x.MaterialId == id, cancellationToken) ||
             await db.PurchaseInvoiceLines.AnyAsync(
                x => x.MaterialId == id && x.PurchaseInvoice.CancelledUtc == null, cancellationToken) ||
             await db.StockMovements.AnyAsync(x => x.MaterialId == id, cancellationToken) ||
             await db.MaterialTransfers.AnyAsync(x => x.MaterialId == id, cancellationToken)))
            return Conflict("Cannot change material unit after purchase or stock activity, including pending drafts.");

        Apply(material, request);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            return Conflict("Material code already exists.");
        }

        await transaction.CommitAsync(cancellationToken);
        return Ok(Map(material));
    }

    [Authorize(Roles = UserRoles.MaterialEditors)]
[HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(
        int id, StatusRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await stock.LockAsync("SRMaterialCatalog", cancellationToken);
        var material = await db.Materials.FindAsync([id], cancellationToken);
        if (material is null)
            return NotFound();

        if (request.IsActive && !material.IsActive && !await ValidateCatalogAsync(new MaterialRequest
            {
                Category = material.Category, Unit = material.Unit,
                ClassificationId = material.ClassificationId, UnitId = material.UnitId
            }, cancellationToken))
            return Conflict("Activate the linked unit and category hierarchy before reactivating the material.");

        if (!request.IsActive && material.IsActive)
        {
            if (await db.PurchaseInvoiceLines.AnyAsync(x => x.MaterialId == id &&
                    x.PurchaseInvoice.Receipt == null && x.PurchaseInvoice.CancelledUtc == null, cancellationToken))
                return Conflict("Material has pending purchase invoices. Resolve them before deactivating.");
            if (await db.MaterialTransfers.AnyAsync(x => x.MaterialId == id &&
                    x.RemainingQuantity > 0, cancellationToken))
                return Conflict("Material has pending transfers. Resolve them before deactivating.");

            // Include inactive locations and check every balance separately.
            var sites = await db.Sites.AsNoTracking().Select(x => x.Id).ToArrayAsync(cancellationToken);
            var warehouses = await db.Warehouses.AsNoTracking().Select(x => x.Id).ToArrayAsync(cancellationToken);
            var balances = await stock.ReadBalancesAsync(sites, [id], cancellationToken, warehouses);
            if (balances.Values.Any(x => x.Quantity != 0m))
                return Conflict("Material has remaining stock at a site or warehouse. Resolve stock before deactivating.");
        }

        material.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private bool ValidateText(MaterialRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Category))
            ModelState.AddModelError(nameof(request.Category), "Material category is required.");
        if (string.IsNullOrWhiteSpace(request.Unit))
            ModelState.AddModelError(nameof(request.Unit), "Unit of measure is required.");
        return ModelState.IsValid;
    }

    private async Task<bool> ValidateCatalogAsync(
        MaterialRequest request, CancellationToken cancellationToken)
    {
        if (request.ClassificationId is null && request.UnitId is null)
            return true; // Existing integrations remain usable; new UI always supplies both.
        if (request.ClassificationId is not > 0 || request.UnitId is not > 0)
        {
            ModelState.AddModelError("classificationId",
                "Select an active category and an active unit.");
            return false;
        }

        var category = await db.MaterialClassifications.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.ClassificationId, cancellationToken);
        var unit = await db.MaterialUnits.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.UnitId, cancellationToken);
        if (category is null || category.Level != "Category" || !category.IsActive
            || unit is null || !unit.IsActive)
        {
            ModelState.AddModelError("classificationId",
                "Selected category or unit is inactive or invalid.");
            return false;
        }

        var subgroup = await db.MaterialClassifications.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == category.ParentId, cancellationToken);
        var group = subgroup is null ? null :
            await db.MaterialClassifications.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == subgroup.ParentId, cancellationToken);
        if (subgroup?.Level != "Subgroup" || !subgroup.IsActive
            || group?.Level != "Group" || !group.IsActive)
        {
            ModelState.AddModelError("classificationId",
                "Category must belong to an active subgroup and group.");
            return false;
        }
        // Prevent clients sending mismatched text and FK values.
        if (!string.Equals(request.Category.Trim(), category.Name,
                StringComparison.OrdinalIgnoreCase)
            || (!string.Equals(request.Unit.Trim(), unit.Code, StringComparison.OrdinalIgnoreCase)
                && !(long.TryParse(unit.Code, out _) && string.Equals(request.Unit.Trim(), unit.Symbol, StringComparison.OrdinalIgnoreCase))))
        {
            ModelState.AddModelError("classificationId",
                "Category and unit must match the selected master records.");
        }
        return ModelState.IsValid;
    }

    private static void Apply(Material material, MaterialRequest request)
    {
        material.Code = request.Code.Trim().ToUpperInvariant();
        material.Name = string.IsNullOrWhiteSpace(request.Name) ? material.Code : request.Name.Trim();
        material.Category = request.Category.Trim();
        material.Unit = request.Unit.Trim();
        material.ClassificationId = request.ClassificationId;
        material.UnitId = request.UnitId;
        // An identity-only edit must not overwrite settings from older records.
        if (request.StandardRate is decimal rate) material.StandardRate = rate;
        if (request.ReorderLevel is decimal reorder) material.ReorderLevel = reorder;
    }

    private static MaterialResponse Map(Material material) =>
        new(material.Id, material.Code, material.Name, material.Category,
            material.Unit, material.StandardRate, material.ReorderLevel, material.IsActive,
            material.ClassificationId, material.UnitId);

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
