using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/day-book")]
public sealed class DayBookController(ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<DayBookEntryResponse>>> List(
        [FromQuery] int? moneyAccountId,
        [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (moneyAccountId is <= 0 || page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
            (fromDate.HasValue && toDate.HasValue && fromDate > toDate))
            return BadRequest("Invalid day-book filters.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var directCashQuery = db.CustomerCashEntries.AsNoTracking().AsQueryable();
        var supplierCashQuery = db.SupplierCashEntries.AsNoTracking().AsQueryable();
        var transfersQuery = db.MoneyTransfers.AsNoTracking().AsQueryable();
        var receiptsQuery = db.CustomerReceipts.AsNoTracking().AsQueryable();
        var reversalsQuery = db.CustomerReceiptReversals.AsNoTracking().AsQueryable();
        var allocationsQuery = db.SupplierPaymentAllocations.AsNoTracking().AsQueryable();
        var supplierReversalsQuery = db.SupplierPaymentReversals.AsNoTracking()
            .Where(x => x.Payment.Allocation != null);

        if (moneyAccountId.HasValue)
        {
            var accountId = moneyAccountId.Value;
            directCashQuery = directCashQuery.Where(x => x.MoneyAccountId == accountId);
            supplierCashQuery = supplierCashQuery.Where(x => x.MoneyAccountId == accountId);
            transfersQuery = transfersQuery.Where(x =>
                x.FromAccountId == accountId || x.ToAccountId == accountId);
            receiptsQuery = receiptsQuery.Where(x => x.MoneyAccountId == accountId);
            reversalsQuery = reversalsQuery.Where(
                x => x.Receipt.MoneyAccountId == accountId);
            allocationsQuery = allocationsQuery.Where(x => x.MoneyAccountId == accountId);
            supplierReversalsQuery = supplierReversalsQuery.Where(x =>
                x.Payment.Allocation!.MoneyAccountId == accountId);
        }
        if (fromDate.HasValue)
        {
            directCashQuery = directCashQuery.Where(x => x.EntryDate >= fromDate.Value);
            supplierCashQuery = supplierCashQuery.Where(x => x.EntryDate >= fromDate.Value);
            transfersQuery = transfersQuery.Where(x => x.TransferDate >= fromDate.Value);
            receiptsQuery = receiptsQuery.Where(x => x.ReceiptDate >= fromDate.Value);
            reversalsQuery = reversalsQuery.Where(
                x => x.ReversalDate >= fromDate.Value);
            allocationsQuery = allocationsQuery.Where(
                x => x.Payment.PaymentDate >= fromDate.Value);
            supplierReversalsQuery = supplierReversalsQuery.Where(x =>
                x.ReversalDate >= fromDate.Value);
        }
        if (toDate.HasValue)
        {
            directCashQuery = directCashQuery.Where(x => x.EntryDate <= toDate.Value);
            supplierCashQuery = supplierCashQuery.Where(x => x.EntryDate <= toDate.Value);
            transfersQuery = transfersQuery.Where(x => x.TransferDate <= toDate.Value);
            receiptsQuery = receiptsQuery.Where(x => x.ReceiptDate <= toDate.Value);
            reversalsQuery = reversalsQuery.Where(
                x => x.ReversalDate <= toDate.Value);
            allocationsQuery = allocationsQuery.Where(
                x => x.Payment.PaymentDate <= toDate.Value);
            supplierReversalsQuery = supplierReversalsQuery.Where(x =>
                x.ReversalDate <= toDate.Value);
        }

        var transfers = await transfersQuery
            .Include(x => x.FromAccount).Include(x => x.ToAccount)
            .ToListAsync(cancellationToken);
        var receipts = await receiptsQuery
            .Include(x => x.Account).Include(x => x.Issue)
            .ToListAsync(cancellationToken);
        var reversals = await reversalsQuery
            .Include(x => x.Receipt).ThenInclude(x => x.Account)
            .Include(x => x.Receipt).ThenInclude(x => x.Issue)
            .ToListAsync(cancellationToken);
        var allocations = await allocationsQuery
            .Include(x => x.Account)
            .Include(x => x.Payment).ThenInclude(x => x.Invoice)
                .ThenInclude(x => x.Supplier)
            .ToListAsync(cancellationToken);

        var supplierReversals = await supplierReversalsQuery
            .Include(x => x.Payment).ThenInclude(x => x.Allocation)
                .ThenInclude(x => x!.Account)
            .Include(x => x.Payment).ThenInclude(x => x.Invoice)
                .ThenInclude(x => x.Supplier)
            .ToListAsync(cancellationToken);

        var directCash = await directCashQuery.Include(x => x.Customer).Include(x => x.Account)
            .ToListAsync(cancellationToken);
        var supplierCash = await supplierCashQuery.Include(x => x.Supplier).Include(x => x.Account)
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var rows = new List<DayBookEntryResponse>();
        foreach (var entry in directCash)
            rows.Add(new DayBookEntryResponse(
                $"CustomerCash-{entry.Id}", entry.MoneyAccountId, entry.Account.Name,
                entry.Account.Type.ToString(), entry.Direction == "In" ? "Customer Cash In" : "Customer Cash Out",
                $"CC-{entry.Id:D6}", entry.EntryDate, entry.PostedUtc, entry.Customer.Name,
                string.IsNullOrWhiteSpace(entry.Reference) ? entry.Notes : entry.Reference + " · " + entry.Notes,
                entry.Direction == "In" ? entry.Amount : 0m, entry.Direction == "Out" ? entry.Amount : 0m));
        foreach (var entry in supplierCash)
            rows.Add(new DayBookEntryResponse(
                $"SupplierCash-{entry.Id}", entry.MoneyAccountId, entry.Account.Name,
                entry.Account.Type.ToString(), entry.Direction == "In" ? "Supplier Cash In" : "Supplier Cash Out",
                $"SC-{entry.Id:D6}", entry.EntryDate, entry.PostedUtc, entry.Supplier.Name,
                string.IsNullOrWhiteSpace(entry.Reference) ? entry.Notes : entry.Reference + " · " + entry.Notes,
                entry.Direction == "In" ? entry.Amount : 0m, entry.Direction == "Out" ? entry.Amount : 0m));
        foreach (var transfer in transfers)
        {
            if (!moneyAccountId.HasValue ||
                transfer.FromAccountId == moneyAccountId)
                rows.Add(new DayBookEntryResponse(
                    $"Transfer-Out-{transfer.Id}", transfer.FromAccountId,
                    transfer.FromAccount.Name, transfer.FromAccount.Type.ToString(),
                    "Transfer Out", transfer.Reference, transfer.TransferDate,
                    transfer.PostedUtc, transfer.ToAccount.Name, transfer.Notes,
                    0m, transfer.Amount));
            if (!moneyAccountId.HasValue ||
                transfer.ToAccountId == moneyAccountId)
                rows.Add(new DayBookEntryResponse(
                    $"Transfer-In-{transfer.Id}", transfer.ToAccountId,
                    transfer.ToAccount.Name, transfer.ToAccount.Type.ToString(),
                    "Transfer In", transfer.Reference, transfer.TransferDate,
                    transfer.PostedUtc, transfer.FromAccount.Name, transfer.Notes,
                    transfer.Amount, 0m));
        }
        foreach (var group in receipts.GroupBy(x => x.VoucherId ?? x.Id))
        {
            var receipt = group.OrderBy(x => x.Id).First();
            rows.Add(new DayBookEntryResponse(
                $"CustomerReceipt-{receipt.Id}", receipt.MoneyAccountId,
                receipt.Account.Name, receipt.Account.Type.ToString(),
                "Customer Receipt", receipt.Reference, receipt.ReceiptDate,
                receipt.PostedUtc, receipt.Issue.CustomerName, receipt.Notes,
                group.Sum(x => x.Amount), 0m));
        }

        foreach (var group in reversals.GroupBy(x => x.Receipt.VoucherId ?? x.Receipt.Id))
        {
            var reversal = group.OrderBy(x => x.Receipt.Id).First();
            rows.Add(new DayBookEntryResponse(
                $"CustomerReceiptReversal-{reversal.Id}",
                reversal.Receipt.MoneyAccountId,
                reversal.Receipt.Account.Name,
                reversal.Receipt.Account.Type.ToString(),
                "Receipt Reversal", reversal.Receipt.Reference,
                reversal.ReversalDate, reversal.PostedUtc,
                reversal.Receipt.Issue.CustomerName, reversal.Reason,
                0m, group.Sum(x => x.Receipt.Amount)));
        }

        foreach (var group in allocations.GroupBy(x => x.Payment.VoucherId ?? x.Payment.Id))
        {
            var allocation = group.OrderBy(x => x.Payment.Id).First();
            rows.Add(new DayBookEntryResponse(
                $"SupplierPayment-{allocation.Id}", allocation.MoneyAccountId,
                allocation.Account.Name, allocation.Account.Type.ToString(),
                "Supplier Payment", allocation.Payment.Reference,
                allocation.Payment.PaymentDate, allocation.AllocatedUtc,
                allocation.Payment.Invoice.Supplier.Name,
                allocation.Payment.Notes, 0m, group.Sum(x => x.Payment.Amount)));
        }

        foreach (var group in supplierReversals.GroupBy(x => x.Payment.VoucherId ?? x.Payment.Id))
        {
            var reversal = group.OrderBy(x => x.Payment.Id).First();
            var payment = reversal.Payment;
            var allocation = payment.Allocation!;
            rows.Add(new DayBookEntryResponse(
                $"SupplierPaymentReversal-{reversal.Id}", allocation.MoneyAccountId,
                allocation.Account.Name, allocation.Account.Type.ToString(),
                "Supplier Payment Reversal", payment.Reference,
                reversal.ReversalDate, reversal.PostedUtc,
                payment.Invoice.Supplier.Name, reversal.Reason,
                group.Sum(x => x.Payment.Amount), 0m));
        }

        var ordered = rows.OrderBy(x => x.PostedUtc).ThenBy(x => x.Id).ToList();
        return Ok(new PagedResult<DayBookEntryResponse>(
            ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            ordered.Count, page, pageSize));
    }
}
