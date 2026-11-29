using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/stock/locations")]
public sealed class StockLocationsController(ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<StockLocationResponse>>> List(
        [FromQuery] bool? active, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid pagination.");
        var sites = db.Sites.AsNoTracking().Select(x => new
        {
            LocationType = "Site", x.Id, x.Code, x.Name,
            ProjectId = (int?)x.ProjectId, ProjectName = (string?)x.Project.Name,
            IsActive = x.IsActive && x.Project.IsActive
        });
        var warehouses = db.Warehouses.AsNoTracking().Select(x => new
        {
            LocationType = "Warehouse", x.Id, x.Code, x.Name,
            ProjectId = (int?)null, ProjectName = (string?)null, x.IsActive
        });
        var query = sites.Concat(warehouses);
        if (active.HasValue) query = query.Where(x => x.IsActive == active.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.Name.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.LocationType).ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new StockLocationResponse(x.LocationType, x.Id, x.Code,
                x.Name, x.ProjectId, x.ProjectName, x.IsActive)).ToListAsync(cancellationToken);
        return Ok(new PagedResult<StockLocationResponse>(items, total, page, pageSize));
    }
}
