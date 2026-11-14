using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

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
        if (page < 1 || pageSize is < 1 or > 100)
            return BadRequest("Page must be positive and pageSize must be between 1 and 100.");

        var query = db.Customers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) ||
                                     x.Name.Contains(term) ||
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
        if (!ValidateText(request))
            return ValidationProblem(ModelState);

        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Customers.AnyAsync(x => x.Code == code, cancellationToken))
            return Conflict("Customer code already exists.");

        var customer = new Customer();
        Apply(customer, request);
        db.Customers.Add(customer);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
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
        if (!ValidateText(request))
            return ValidationProblem(ModelState);

        var customer = await db.Customers.FindAsync([id], cancellationToken);
        if (customer is null)
            return NotFound();

        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Customers.AnyAsync(
            x => x.Id != id && x.Code == code, cancellationToken))
            return Conflict("Customer code already exists.");

        Apply(customer, request);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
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

    private bool ValidateText(CustomerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            ModelState.AddModelError(nameof(request.Code), "Customer code is required.");
        if (string.IsNullOrWhiteSpace(request.Name))
            ModelState.AddModelError(nameof(request.Name), "Customer name is required.");
        return ModelState.IsValid;
    }

    private static void Apply(Customer customer, CustomerRequest request)
    {
        customer.Code = request.Code.Trim().ToUpperInvariant();
        customer.Name = request.Name.Trim();
        customer.ContactName = request.ContactName?.Trim() ?? "";
        customer.Phone = request.Phone?.Trim() ?? "";
        customer.City = request.City?.Trim() ?? "";
    }

    private static CustomerResponse Map(Customer customer) =>
        new(customer.Id, customer.Code, customer.Name, customer.ContactName,
            customer.Phone, customer.City, customer.IsActive, null);

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
