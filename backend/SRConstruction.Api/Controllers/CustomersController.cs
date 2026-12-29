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
[Route("api/customers")]
public sealed class CustomersController(ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<CustomerResponse>>> List(
        [FromQuery] string? search, [FromQuery] bool? active,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Page must be positive and pageSize must be between 1 and 100.");

        var query = db.Customers.AsNoTracking();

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
            .Select(x => new CustomerResponse(x.Id, x.Code, x.Name,
                x.ContactName, x.Phone, x.City, x.IsActive, null))
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<CustomerResponse>(items, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CustomerResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new CustomerResponse(x.Id, x.Code, x.Name,
                x.ContactName, x.Phone, x.City, x.IsActive, null))
            .FirstOrDefaultAsync(cancellationToken);

        return customer is null ? NotFound() : Ok(customer);
    }

    [Authorize(Roles = UserRoles.CustomerEditors)]
    [HttpPost]
    public async Task<ActionResult<CustomerResponse>> Create(
        CustomerRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateText(request, out var phone))
            return ValidationProblem(ModelState);

        await using var mobileLock = await PartyMobileNumbers.LockAsync(db, phone, cancellationToken, "Customers");
        if (string.IsNullOrWhiteSpace(request.Code))
            request.Code = await MasterCodes.NextAsync(db.Customers.Select(x => x.Code), cancellationToken);
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Customers.AnyAsync(x => x.Code == code, cancellationToken))
            return Conflict("Customer code already exists.");

        if (await PartyMobileNumbers.ExistsAsync(db, phone, null, null, cancellationToken))
            return DuplicateMobile();

        var normalizedName = request.Name.Trim().ToUpperInvariant();
        var normalizedCity = (request.City ?? "").Trim().ToUpperInvariant();
        if (phone.Length == 0 && await db.Customers.AnyAsync(x => x.Phone == ""
            && x.Name.Trim().ToUpper() == normalizedName && x.City.Trim().ToUpper() == normalizedCity, cancellationToken))
            return Conflict("Customer name already exists at this location. Select the existing record or provide a distinct mobile number.");

        var customer = new Customer();
        Apply(customer, request, phone);
        db.Customers.Add(customer);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (mobileLock is not null)
                await mobileLock.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            if (ex.InnerException!.Message.Contains("IX_Customers_Phone", StringComparison.Ordinal))
                return DuplicateMobile();
            return Conflict("Customer code already exists.");
        }

        return CreatedAtAction(nameof(Get),
            new { id = customer.Id }, Map(customer));
    }

    [Authorize(Roles = UserRoles.CustomerEditors)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<CustomerResponse>> Update(
        int id, CustomerRequest request, CancellationToken cancellationToken)
    {
        if (!ValidateText(request, out var phone))
            return ValidationProblem(ModelState);

        var customer = await db.Customers.FindAsync([id], cancellationToken);
        if (customer is null)
            return NotFound();

        await using var mobileLock = await PartyMobileNumbers.LockAsync(db, phone, cancellationToken, "Customers");
        if (string.IsNullOrWhiteSpace(request.Code)) request.Code = customer.Code;
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Customers.AnyAsync(
            x => x.Id != id && x.Code == code, cancellationToken))
            return Conflict("Customer code already exists.");

        if (await PartyMobileNumbers.ExistsAsync(db, phone, id, null, cancellationToken))
            return DuplicateMobile();

        var normalizedName = request.Name.Trim().ToUpperInvariant();
        var normalizedCity = (request.City ?? "").Trim().ToUpperInvariant();
        if (phone.Length == 0 && await db.Customers.AnyAsync(x => x.Id != id && x.Phone == ""
            && x.Name.Trim().ToUpper() == normalizedName && x.City.Trim().ToUpper() == normalizedCity, cancellationToken))
            return Conflict("Customer name already exists at this location. Select the existing record or provide a distinct mobile number.");

        Apply(customer, request, phone);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (mobileLock is not null)
                await mobileLock.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            if (ex.InnerException!.Message.Contains("IX_Customers_Phone", StringComparison.Ordinal))
                return DuplicateMobile();
            return Conflict("Customer code already exists.");
        }

        return Ok(Map(customer));
    }

    [Authorize(Roles = UserRoles.CustomerEditors)]
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(
        int id, StatusRequest request, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.FindAsync([id], cancellationToken);
        if (customer is null)
            return NotFound();

        customer.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private bool ValidateText(CustomerRequest request, out string phone)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            ModelState.AddModelError(nameof(request.Name), "Customer name is required.");
        if (!PartyMobileNumbers.TryNormalize(request.Phone, out phone))
            ModelState.AddModelError(nameof(request.Phone), PartyMobileNumbers.InvalidMessage);
        return ModelState.IsValid;
    }

    private ActionResult DuplicateMobile()
    {
        ModelState.AddModelError("Phone", PartyMobileNumbers.DuplicateMessage);
        return ValidationProblem(statusCode: StatusCodes.Status409Conflict);
    }

    private static void Apply(Customer customer, CustomerRequest request, string phone)
    {
        customer.Code = request.Code.Trim().ToUpperInvariant();
        customer.Name = request.Name.Trim();
        customer.ContactName = request.ContactName?.Trim() ?? "";
        customer.Phone = phone;
        customer.City = request.City?.Trim() ?? "";
    }

    private static CustomerResponse Map(Customer customer) =>
        new(customer.Id, customer.Code, customer.Name, customer.ContactName,
            customer.Phone, customer.City, customer.IsActive, null);

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
