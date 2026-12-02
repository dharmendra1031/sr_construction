using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/sales-history")]
public sealed class SalesHistoryController(ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<RaBillResponse>>> List(
        [FromQuery] int? projectId, [FromQuery] int? customerId,
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (projectId is <= 0 || customerId is <= 0 ||
            page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
            (fromDate.HasValue && toDate.HasValue && fromDate > toDate))
            return BadRequest("Invalid history filter or pagination.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var query = db.RaBills.AsNoTracking().Where(x => x.Issue != null);
        if (projectId.HasValue)
            query = query.Where(x => x.ProjectId == projectId.Value);
        if (customerId.HasValue)
            query = query.Where(x => x.Issue!.CustomerId == customerId.Value);
        if (fromDate.HasValue)
            query = query.Where(x => x.BillDate >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(x => x.BillDate <= toDate.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.BillNumber.Contains(term) ||
                                     x.Project.Name.Contains(term) ||
                                     x.Issue!.CustomerName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var bills = await query.Include(x => x.Project).ThenInclude(x => x.Customer)
            .Include(x => x.Lines)
            .Include(x => x.Issue).ThenInclude(x => x!.CreditNotes)
            .Include(x => x.Issue).ThenInclude(x => x!.Receipts)
                .ThenInclude(x => x.Reversal)
            .AsSplitQuery()
            .OrderByDescending(x => x.Issue!.IssuedUtc)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return Ok(new PagedResult<RaBillResponse>(
            bills.Select(RaBillsController.Map).ToList(), total, page, pageSize));
    }
}
