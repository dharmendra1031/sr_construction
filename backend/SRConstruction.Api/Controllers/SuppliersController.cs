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
[Route("api/suppliers")]
public sealed class SuppliersController(ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SupplierResponse>>> List(
        [FromQuery] string? search, [FromQuery] bool? active,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Page must be positive and pageSize must be between 1 and 100.");

        var query = db.Suppliers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) ||
                                     x.Name.Contains(term) ||
                                     x.ContactName.Contains(term) ||
                                     x.Phone.Contains(term) ||
                                     x.City.Contains(term));
        }

        if (active.HasValue)
            query = query.Where(x => x.IsActive == active.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new SupplierResponse(x.Id, x.Code, x.Name,
                x.ContactName, x.Phone, x.City, x.IsActive, null))
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<SupplierResponse>(items, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupplierResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var supplier = await db.Suppliers.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new SupplierResponse(x.Id, x.Code, x.Name,
                x.ContactName, x.Phone, x.City, x.IsActive, null))
            .FirstOrDefaultAsync(cancellationToken);

        return supplier is null ? NotFound() : Ok(supplier);
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public async Task<ActionResult<SupplierResponse>> Create(
        SupplierRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateText(request, out var phone))
            return ValidationProblem(ModelState);

        await using var mobileLock = await PartyMobileNumbers.LockAsync(db, phone, cancellationToken, "Suppliers");
        if (string.IsNullOrWhiteSpace(request.Code))
            request.Code = await MasterCodes.NextAsync(db.Suppliers.Select(x => x.Code), cancellationToken);
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Suppliers.AnyAsync(x => x.Code == code, cancellationToken))
            return Conflict("Supplier code already exists.");

        if (await PartyMobileNumbers.ExistsAsync(db, phone, null, null, cancellationToken))
            return DuplicateMobile();

        var normalizedName = request.Name.Trim().ToUpperInvariant();
        var normalizedCity = (request.City ?? "").Trim().ToUpperInvariant();
        if (phone.Length == 0 && await db.Suppliers.AnyAsync(x => x.Phone == ""
            && x.Name.Trim().ToUpper() == normalizedName && x.City.Trim().ToUpper() == normalizedCity, cancellationToken))
            return Conflict("Supplier name already exists at this location. Select the existing record or provide a distinct mobile number.");

        var supplier = new Supplier();
        Apply(supplier, request, phone);
        db.Suppliers.Add(supplier);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (mobileLock is not null)
                await mobileLock.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            if (ex.InnerException!.Message.Contains("IX_Suppliers_Phone", StringComparison.Ordinal))
                return DuplicateMobile();
            return Conflict("Supplier code already exists.");
        }

        return CreatedAtAction(nameof(Get),
            new { id = supplier.Id }, Map(supplier));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<SupplierResponse>> Update(
        int id, SupplierRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateText(request, out var phone))
            return ValidationProblem(ModelState);

        var supplier = await db.Suppliers.FindAsync([id], cancellationToken);
        if (supplier is null)
            return NotFound();

        await using var mobileLock = await PartyMobileNumbers.LockAsync(db, phone, cancellationToken, "Suppliers");
        if (string.IsNullOrWhiteSpace(request.Code)) request.Code = supplier.Code;
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Suppliers.AnyAsync(
            x => x.Id != id && x.Code == code, cancellationToken))
            return Conflict("Supplier code already exists.");

        if (await PartyMobileNumbers.ExistsAsync(db, phone, null, id, cancellationToken))
            return DuplicateMobile();

        var normalizedName = request.Name.Trim().ToUpperInvariant();
        var normalizedCity = (request.City ?? "").Trim().ToUpperInvariant();
        if (phone.Length == 0 && await db.Suppliers.AnyAsync(x => x.Id != id && x.Phone == ""
            && x.Name.Trim().ToUpper() == normalizedName && x.City.Trim().ToUpper() == normalizedCity, cancellationToken))
            return Conflict("Supplier name already exists at this location. Select the existing record or provide a distinct mobile number.");

        Apply(supplier, request, phone);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (mobileLock is not null)
                await mobileLock.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            if (ex.InnerException!.Message.Contains("IX_Suppliers_Phone", StringComparison.Ordinal))
                return DuplicateMobile();
            return Conflict("Supplier code already exists.");
        }

        return Ok(Map(supplier));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(
        int id, StatusRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var supplier = await db.Suppliers.FindAsync([id], cancellationToken);
        if (supplier is null)
            return NotFound();

        if (!request.IsActive && supplier.IsActive &&
            await db.PurchaseInvoices.AnyAsync(x => x.SupplierId == id && x.Receipt == null && x.CancelledUtc == null, cancellationToken))
            return Conflict("Receive pending purchase invoices before deactivating the supplier.");

        supplier.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    private bool ValidateText(SupplierRequest request, out string phone)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            ModelState.AddModelError(nameof(request.Name), "Supplier name is required.");
        if (!PartyMobileNumbers.TryNormalize(request.Phone, out phone))
            ModelState.AddModelError(nameof(request.Phone), PartyMobileNumbers.InvalidMessage);
        return ModelState.IsValid;
    }

    private ActionResult DuplicateMobile()
    {
        ModelState.AddModelError("Phone", PartyMobileNumbers.DuplicateMessage);
        return ValidationProblem(statusCode: StatusCodes.Status409Conflict);
    }

    private static void Apply(Supplier supplier, SupplierRequest request, string phone)
    {
        supplier.Code = request.Code.Trim().ToUpperInvariant();
        supplier.Name = request.Name.Trim();
        supplier.ContactName = request.ContactName?.Trim() ?? "";
        supplier.Phone = phone;
        supplier.City = request.City?.Trim() ?? "";
    }

    private static SupplierResponse Map(Supplier supplier) =>
        new(supplier.Id, supplier.Code, supplier.Name, supplier.ContactName,
            supplier.Phone, supplier.City, supplier.IsActive, null);

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
