using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Services;

// Call with the existing invoice/bill line, credit, payment and reversal navigations loaded.
internal static class FinancialOutstanding
{
    public static decimal Receivable(RaBillIssue issue) =>
        issue.Amount - issue.CreditNotes.Sum(x => x.Amount)
        - issue.Receipts.Where(x => x.Reversal is null).Sum(x => x.Amount);

    public static decimal Payable(PurchaseInvoice invoice) =>
        invoice.Lines.Sum(x => decimal.Round(x.Quantity * x.UnitPrice, 2,
            MidpointRounding.AwayFromZero) - x.Returns.Sum(r => r.Amount))
        - invoice.Payments.Where(x => x.Reversal is null).Sum(x => x.Amount)
        - (invoice.Withholding?.Amount ?? 0m);
}
