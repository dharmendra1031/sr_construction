using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Services;

public sealed record BankBookEntry(
    string Kind, int SourceId, DateOnly Date, string Reference,
    decimal MoneyIn, decimal MoneyOut)
{
    public string Direction => MoneyIn > 0 ? "In" : "Out";
    public decimal Amount => MoneyIn > 0 ? MoneyIn : MoneyOut;
}

public static class BankBookEntries
{
    public static async Task<List<BankBookEntry>> ReadAsync(
        ConstructionDbContext db, int accountId, DateOnly? through,
        CancellationToken cancellationToken)
    {
        var entries = new List<BankBookEntry>();
        var transfers = db.MoneyTransfers.AsNoTracking().Where(x =>
            x.FromAccountId == accountId || x.ToAccountId == accountId);
        if (through.HasValue)
            transfers = transfers.Where(x => x.TransferDate <= through.Value);
        entries.AddRange((await transfers.Select(x => new
        {
            x.Id, x.FromAccountId, x.ToAccountId, x.Amount, x.TransferDate, x.Reference
        }).ToListAsync(cancellationToken)).Select(x =>
            x.ToAccountId == accountId
                ? new BankBookEntry("TransferIn", x.Id, x.TransferDate, x.Reference, x.Amount, 0)
                : new BankBookEntry("TransferOut", x.Id, x.TransferDate, x.Reference, 0, x.Amount)));

        var receipts = db.CustomerReceipts.AsNoTracking()
            .Where(x => x.MoneyAccountId == accountId);
        if (through.HasValue)
            receipts = receipts.Where(x => x.ReceiptDate <= through.Value);
        entries.AddRange((await receipts.Select(x => new
        {
            x.Id, x.VoucherId, x.ReceiptDate, x.Reference, x.Amount
        }).ToListAsync(cancellationToken)).GroupBy(x => x.VoucherId ?? x.Id).Select(group =>
        {
            var root = group.OrderBy(x => x.Id).First();
            return new BankBookEntry("CustomerReceipt", root.Id, root.ReceiptDate, root.Reference, group.Sum(x => x.Amount), 0);
        }));

        var receiptReversals = db.CustomerReceiptReversals.AsNoTracking()
            .Where(x => x.Receipt.MoneyAccountId == accountId);
        if (through.HasValue)
            receiptReversals = receiptReversals.Where(x => x.ReversalDate <= through.Value);
        entries.AddRange((await receiptReversals.Select(x => new
        {
            x.Id, x.ReversalDate, x.Receipt.Reference, x.Receipt.Amount,
            ReceiptId = x.Receipt.Id, x.Receipt.VoucherId
        }).ToListAsync(cancellationToken)).GroupBy(x => x.VoucherId ?? x.ReceiptId).Select(group =>
        {
            var root = group.OrderBy(x => x.ReceiptId).First();
            return new BankBookEntry("CustomerReceiptReversal", root.Id, root.ReversalDate,
                root.Reference, 0, group.Sum(x => x.Amount));
        }));

        var payments = db.SupplierPaymentAllocations.AsNoTracking()
            .Where(x => x.MoneyAccountId == accountId);
        if (through.HasValue)
            payments = payments.Where(x => x.Payment.PaymentDate <= through.Value);
        entries.AddRange((await payments.Select(x => new
        {
            x.Id, x.Payment.PaymentDate, x.Payment.Reference, x.Payment.Amount,
            PaymentId = x.Payment.Id, x.Payment.VoucherId
        }).ToListAsync(cancellationToken)).GroupBy(x => x.VoucherId ?? x.PaymentId).Select(group =>
        {
            var root = group.OrderBy(x => x.PaymentId).First();
            return new BankBookEntry("SupplierPayment", root.Id, root.PaymentDate, root.Reference, 0, group.Sum(x => x.Amount));
        }));

        var paymentReversals = db.SupplierPaymentReversals.AsNoTracking()
            .Where(x => x.Payment.Allocation != null &&
                x.Payment.Allocation.MoneyAccountId == accountId);
        if (through.HasValue)
            paymentReversals = paymentReversals.Where(x => x.ReversalDate <= through.Value);
        entries.AddRange((await paymentReversals.Select(x => new
        {
            x.Id, x.ReversalDate, x.Payment.Reference, x.Payment.Amount,
            PaymentId = x.Payment.Id, x.Payment.VoucherId
        }).ToListAsync(cancellationToken)).GroupBy(x => x.VoucherId ?? x.PaymentId).Select(group =>
        {
            var root = group.OrderBy(x => x.PaymentId).First();
            return new BankBookEntry("SupplierPaymentReversal", root.Id, root.ReversalDate, root.Reference, group.Sum(x => x.Amount), 0);
        }));

        var directCash = db.CustomerCashEntries.AsNoTracking().Where(x => x.MoneyAccountId == accountId);
        if (through.HasValue) directCash = directCash.Where(x => x.EntryDate <= through.Value);
        entries.AddRange((await directCash.ToListAsync(cancellationToken)).Select(x =>
            new BankBookEntry("CustomerCash", x.Id, x.EntryDate,
                string.IsNullOrWhiteSpace(x.Reference) ? $"CC-{x.Id:D6}" : x.Reference,
                x.Direction == "In" ? x.Amount : 0m, x.Direction == "Out" ? x.Amount : 0m)));

        var supplierCash = db.SupplierCashEntries.AsNoTracking().Where(x => x.MoneyAccountId == accountId);
        if (through.HasValue) supplierCash = supplierCash.Where(x => x.EntryDate <= through.Value);
        entries.AddRange((await supplierCash.ToListAsync(cancellationToken)).Select(x =>
            new BankBookEntry("SupplierCash", x.Id, x.EntryDate,
                string.IsNullOrWhiteSpace(x.Reference) ? $"SC-{x.Id:D6}" : x.Reference,
                x.Direction == "In" ? x.Amount : 0m, x.Direction == "Out" ? x.Amount : 0m)));

        return entries;
    }
}
