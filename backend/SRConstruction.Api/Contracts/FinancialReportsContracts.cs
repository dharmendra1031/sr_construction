namespace SRConstruction.Api.Contracts;

public sealed record SupplierLedgerEntryResponse(
    string Id, int SupplierId, string SupplierName, int? PurchaseInvoiceId,
    string? InvoiceNumber, string Type, string Number, DateOnly Date,
    DateTime PostedUtc, string Description, decimal Debit,
    decimal Credit, decimal Balance, decimal CashIn = 0m, decimal CashOut = 0m);

public sealed record DayBookEntryResponse(
    string Id, int MoneyAccountId, string AccountName, string AccountType,
    string Type, string Number, DateOnly Date, DateTime PostedUtc,
    string Party, string Description, decimal Debit, decimal Credit);
