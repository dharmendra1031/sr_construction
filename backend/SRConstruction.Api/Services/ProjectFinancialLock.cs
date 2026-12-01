using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Services;

// Read inside the existing serializable posting transaction, holding the
// project read through commit to serialize posting against financial closure.
internal static class ProjectFinancialLock
{
    public const string Message = "Project is financially closed. Ask an administrator to reopen it.";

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
