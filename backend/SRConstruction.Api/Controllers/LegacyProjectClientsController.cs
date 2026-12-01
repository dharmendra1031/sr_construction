using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Admin)]
[Route("api/projects/legacy-clients")]
public sealed class LegacyProjectClientsController(ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<LegacyClientReview>> List(CancellationToken cancellationToken)
    {
        if (!await HasLegacySchema(cancellationToken))
            return Ok(new LegacyClientReview(false, []));

        var projects = await db.Database.SqlQuery<UnlinkedProject>($"""
            SELECT p.Id, p.Code, p.Name, p.ClientName AS LegacyClientName,
                   billing.CustomerCount AS BillingCustomerCount,
                   customer.Id AS BillingCustomerId, customer.Name AS BillingCustomerName
            FROM dbo.Projects p
            CROSS APPLY (
                SELECT COUNT(DISTINCT i.CustomerId) AS CustomerCount, MIN(i.CustomerId) AS CustomerId
                FROM dbo.RaBills b JOIN dbo.RaBillIssues i ON i.RaBillId = b.Id
                WHERE b.ProjectId = p.Id
            ) billing
            LEFT JOIN dbo.Customers customer ON billing.CustomerCount = 1 AND customer.Id = billing.CustomerId
            WHERE p.CustomerId IS NULL
            """).OrderBy(x => x.Code).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        return Ok(new LegacyClientReview(true, projects));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Link(int id, LinkRequest request, CancellationToken cancellationToken)
    {
        if (request.CustomerId <= 0)
            return BadRequest("Select a customer.");
        if (!await HasLegacySchema(cancellationToken))
            return Conflict("The project client upgrade is not awaiting client links.");

        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE p SET CustomerId = c.Id
            FROM dbo.Projects p
            JOIN dbo.Customers c ON c.Id = {request.CustomerId}
            WHERE p.Id = {id} AND p.CustomerId IS NULL
              AND (c.IsActive = 1 OR EXISTS (
                  SELECT 1 FROM dbo.RaBills b JOIN dbo.RaBillIssues i ON i.RaBillId = b.Id
                  WHERE b.ProjectId = p.Id AND i.CustomerId = c.Id))
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.RaBills b JOIN dbo.RaBillIssues i ON i.RaBillId = b.Id
                  WHERE b.ProjectId = p.Id AND i.CustomerId <> c.Id)
            """, cancellationToken);
        return changed == 1
            ? NoContent()
            : Conflict("The project was already linked, the customer is unavailable, or the selection conflicts with issued RA bills. Refresh and review.");
    }

    private async Task<bool> HasLegacySchema(CancellationToken cancellationToken) =>
        db.Database.IsSqlServer() && await db.Database.SqlQuery<int>($"""
            SELECT CASE WHEN COL_LENGTH('dbo.Projects', 'ClientName') IS NOT NULL
                         AND COL_LENGTH('dbo.Projects', 'CustomerId') IS NOT NULL
                        THEN 1 ELSE 0 END AS Value
            """).SingleAsync(cancellationToken) == 1;

    public sealed record LinkRequest(int CustomerId);
    public sealed record LegacyClientReview(bool UpgradePending, IReadOnlyList<UnlinkedProject> Projects);

    public sealed record UnlinkedProject(int Id, string Code, string Name, string LegacyClientName,
        int BillingCustomerCount, int? BillingCustomerId, string? BillingCustomerName);
}
