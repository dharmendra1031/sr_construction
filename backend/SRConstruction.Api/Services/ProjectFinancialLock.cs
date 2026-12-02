using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Services;

// Read inside the existing serializable posting transaction, holding the
// project read through commit to serialize posting against financial closure.
internal static class ProjectFinancialLock
{
    public const string Message = "Project is financially closed. Ask an administrator to reopen it.";

    // Bill project IDs are immutable. Discover before entering the posting transaction.
    public static Task<int[]> BillProjectIdsAsync(ConstructionDbContext db,
        IEnumerable<int> billIds, CancellationToken cancellationToken)
    {
        var ids = billIds.Distinct().ToArray();
        return db.RaBills.AsNoTracking().Where(x => ids.Contains(x.Id))
            .Select(x => x.ProjectId).Distinct().ToArrayAsync(cancellationToken);
    }

    // Received invoices cannot be moved, and their sites cannot be reassigned.
    // Warehouse invoices have no project liability.
    public static Task<int[]> ReceivedPurchaseProjectIdsAsync(ConstructionDbContext db,
        IEnumerable<int> invoiceIds, CancellationToken cancellationToken)
    {
        var ids = invoiceIds.Distinct().ToArray();
        return db.PurchaseInvoices.AsNoTracking().Where(x => ids.Contains(x.Id) &&
            x.Receipt != null && x.Site != null)
            .Select(x => x.Site!.ProjectId).Distinct().ToArrayAsync(cancellationToken);
    }

    public static async Task LockProjectsAsync(StockPostingService posting,
        IEnumerable<int> projectIds, CancellationToken cancellationToken)
    {
        foreach (var projectId in projectIds.Distinct().OrderBy(x => x))
            await posting.LockAsync($"SRProjectFinancial:{projectId}", cancellationToken);
    }

    public static Task<bool> AnyBillClosedAsync(ConstructionDbContext db,
        IEnumerable<int> billIds, CancellationToken cancellationToken)
    {
        var ids = billIds.Distinct().ToArray();
        return db.RaBills.AnyAsync(x => ids.Contains(x.Id) &&
            x.Project.FinanciallyClosedUtc != null, cancellationToken);
    }

    public static Task<bool> AnyPurchaseClosedAsync(ConstructionDbContext db,
        IEnumerable<int> invoiceIds, CancellationToken cancellationToken)
    {
        var ids = invoiceIds.Distinct().ToArray();
        return db.PurchaseInvoices.AnyAsync(x => ids.Contains(x.Id) &&
            x.Site != null && x.Site.Project.FinanciallyClosedUtc != null, cancellationToken);
    }
}
