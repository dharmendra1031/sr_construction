using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Services;

internal static class ProjectClosingCheck
{
    // Caller holds a serializable transaction so every check uses one consistent view.
    public static async Task<ProjectClosingCheckResponse> ReadAsync(
        ConstructionDbContext db, StockPostingService stock, Project project,
        CancellationToken cancellationToken, bool legacyBillingActive = false)
    {
        var sites = await db.Sites.AsNoTracking().Where(x => x.ProjectId == project.Id)
            .Select(x => new { x.Id, x.IsActive }).ToListAsync(cancellationToken);
        var activeSites = sites.Count(x => x.IsActive);
        var stockSites = 0;
        foreach (var site in sites)
            if (await stock.HasOutstandingStockAsync(site.Id, cancellationToken))
                stockSites++;

        var bills = await db.RaBills.AsNoTracking().Where(x => x.ProjectId == project.Id)
            .Include(x => x.Issue).ThenInclude(x => x!.CreditNotes)
            .Include(x => x.Issue).ThenInclude(x => x!.Receipts).ThenInclude(x => x.Reversal)
            .AsSplitQuery().ToListAsync(cancellationToken);
        var pendingBills = legacyBillingActive ? bills.Count(x => x.Issue is null) : 0;
        var receivables = bills.Where(x => x.Issue != null)
            .Select(x => FinancialOutstanding.Receivable(x.Issue!)).ToArray();

        // Only purchases attributable to a project through its site; shared warehouse
        // purchases are company liabilities and must not block an unrelated project.
        var invoices = await db.PurchaseInvoices.AsNoTracking()
            .Where(x => x.Site != null && x.Site.ProjectId == project.Id)
            .Include(x => x.Receipt).Include(x => x.Lines).ThenInclude(x => x.Returns)
            .Include(x => x.Payments).ThenInclude(x => x.Reversal)
            .Include(x => x.Payments).ThenInclude(x => x.Allocation)
            .Include(x => x.Withholding).AsSplitQuery().ToListAsync(cancellationToken);
        var pendingPurchases = invoices.Count(x => x.Receipt is null && x.CancelledUtc is null);
        var payables = invoices.Where(x => x.Receipt != null)
            .Select(FinancialOutstanding.Payable).ToArray();
        var unfunded = invoices.SelectMany(x => x.Payments)
            .Where(x => x.Reversal is null && x.Allocation is null).ToArray();

        var blockers = new List<string>();
        if (project.FinanciallyClosedUtc.HasValue) blockers.Add("Project is already financially closed.");
        if (project.IsActive) blockers.Add("Complete project operations first.");
        if (activeSites > 0) blockers.Add("Close all active sites.");
        if (stockSites > 0) blockers.Add("Resolve remaining site stock and pending transfers.");
        if (pendingPurchases > 0) blockers.Add("Receive pending purchase invoices.");
        if (pendingBills > 0) blockers.Add("Issue pending RA bills.");
        // Do not let negative balances in one document hide unpaid amounts in another.
        if (receivables.Any(x => x != 0m)) blockers.Add("Settle all project RA bills.");
        if (payables.Any(x => x != 0m)) blockers.Add("Settle all project supplier invoices.");
        if (unfunded.Length > 0) blockers.Add("Fund or reverse pending supplier payments.");

        return new ProjectClosingCheckResponse(project.Id, !project.IsActive, activeSites,
            stockSites, pendingPurchases, pendingBills,
            receivables.Sum(), receivables.Count(x => x != 0m),
            payables.Sum(), payables.Count(x => x != 0m),
            unfunded.Sum(x => x.Amount), unfunded.Length, blockers.Count == 0, blockers);
    }
}
