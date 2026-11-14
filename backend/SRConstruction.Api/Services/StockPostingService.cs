using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Services;

public sealed class StockPostingService(ConstructionDbContext db)
{
    public async Task<(OpeningStockEntry Opening, decimal Quantity)?> ReadBalanceForUpdateAsync(
        int siteId, int materialId, CancellationToken cancellationToken)
    {
        // The SQL Server update lock serializes all postings for the same site/material.
        // Call this method inside an explicit database transaction.
        var openingQuery = db.Database.IsSqlServer()
            ? db.OpeningStockEntries.FromSqlInterpolated(
                $@"SELECT * FROM dbo.OpeningStockEntries WITH (UPDLOCK, HOLDLOCK)
                   WHERE SiteId = {siteId} AND MaterialId = {materialId}")
            : db.OpeningStockEntries.AsQueryable();

        var opening = await openingQuery.AsNoTracking()
            .Include(x => x.Site).ThenInclude(x => x.Project)
            .Include(x => x.Material)
            .FirstOrDefaultAsync(x => x.SiteId == siteId && x.MaterialId == materialId,
                cancellationToken);

        if (opening is null)
            return null;

        var changes = await db.StockMovements.AsNoTracking()
            .Where(x => x.SiteId == siteId && x.MaterialId == materialId)
            .Select(x => x.QuantityChange)
            .ToListAsync(cancellationToken);

        return (opening, opening.Quantity + changes.Sum());
    }

    public static int? GetUserId(ClaimsPrincipal user)
    {
        var claim = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out var id) && id > 0 ? id : null;
    }
}
