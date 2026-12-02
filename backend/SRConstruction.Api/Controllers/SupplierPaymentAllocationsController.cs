using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/supplier-payment-allocations")]
public sealed class SupplierPaymentAllocationsController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SupplierPaymentAllocationResponse>>> List(
        [FromQuery] int? purchasePaymentId, [FromQuery] int? moneyAccountId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (purchasePaymentId is <= 0 || moneyAccountId is <= 0 ||
            page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid allocation filters.");

        var query = db.SupplierPaymentAllocations.AsNoTracking();
        if (purchasePaymentId.HasValue)
            query = query.Where(x => x.PurchasePaymentId == purchasePaymentId.Value);
        if (moneyAccountId.HasValue)
            query = query.Where(x => x.MoneyAccountId == moneyAccountId.Value);

        var total = await query.CountAsync(cancellationToken);
        var records = await WithDetails(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<SupplierPaymentAllocationResponse>(
            records.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupplierPaymentAllocationResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var allocation = await WithDetails(db.SupplierPaymentAllocations.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return allocation is null ? NotFound() : Ok(Map(allocation));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public async Task<ActionResult<SupplierPaymentAllocationResponse>> Post(
        SupplierPaymentAllocationRequest request,
        CancellationToken cancellationToken)
    {
        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var original = await db.PurchasePayments.AsNoTracking().Where(x => x.Id == request.PurchasePaymentId)
            .Select(x => new { x.VoucherId }).FirstOrDefaultAsync(cancellationToken);
        if (original is null) return BadRequest("Purchase payment does not exist.");
        if (original.VoucherId.HasValue) return Conflict("Fund the complete payment voucher from its register.");
        var keys = await db.PurchasePayments.AsNoTracking().Where(x => x.Id == request.PurchasePaymentId || x.VoucherId == request.PurchasePaymentId)
            .Select(x => new { x.Id, x.PurchaseInvoiceId }).ToListAsync(cancellationToken);
        var ids = keys.Select(x => x.Id).OrderBy(x => x).ToList();
        var projects = await ProjectFinancialLock.ReceivedPurchaseProjectIdsAsync(db, keys.Select(x => x.PurchaseInvoiceId), cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await ProjectFinancialLock.LockProjectsAsync(posting, projects, cancellationToken);
        foreach (var id in keys.Select(x => x.PurchaseInvoiceId).Distinct().OrderBy(x => x))
            await posting.LockInvoiceAsync(id, cancellationToken);
        foreach (var id in ids) await posting.LockAsync($"SRPayment:{id}", cancellationToken);
        await posting.LockAsync($"SRMoney:{request.MoneyAccountId}", cancellationToken);
        var payments = await db.PurchasePayments.Include(x => x.Allocation).Include(x => x.Reversal)
            .Include(x => x.Invoice).ThenInclude(x => x.Supplier).Where(x => ids.Contains(x.Id))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
        if (payments.Count != ids.Count || payments.Count == 0) return BadRequest("Purchase payment does not exist.");
        if (await ProjectFinancialLock.AnyPurchaseClosedAsync(db, payments.Select(x => x.PurchaseInvoiceId), cancellationToken))
            return Conflict(ProjectFinancialLock.Message);
        if (payments.Any(x => x.Reversal != null || x.Allocation != null)) return Conflict("Payment voucher is already allocated or reversed.");
        var account = await db.MoneyAccounts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.MoneyAccountId, cancellationToken);
        if (account is null) return BadRequest("Money account does not exist.");
        if (!account.IsActive) return Conflict("Money account is inactive.");
        if (payments.Any(x => x.PaymentDate < account.OpeningDate)) return Conflict("Payment date precedes account opening.");
        if (payments.Any(x => (x.Method == "Cash" && account.Type != MoneyAccountType.Cash) ||
            (x.Method == "BankTransfer" && account.Type != MoneyAccountType.Bank)))
            return Conflict("Payment method does not match the account type.");
        var balances = await MoneyAccountBalance.ReadAsync(db, [account], cancellationToken);
        if (payments.Sum(x => x.Amount) > balances[account.Id]) return Conflict("Insufficient available cash/bank balance.");
        var now = DateTime.UtcNow;
        var allocations = payments.Select(payment => new SupplierPaymentAllocation
        {
            PurchasePaymentId = payment.Id, Payment = payment, MoneyAccountId = account.Id,
            AllocatedUtc = now, AllocatedByUserId = userId.Value
        }).ToList();
        db.SupplierPaymentAllocations.AddRange(allocations);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Purchase payment is already allocated.");
        }
        var allocation = allocations[0];
        allocation.Account = account;
        return CreatedAtAction(nameof(Get), new { id = allocation.Id }, Map(allocation));
    }

    private static IQueryable<SupplierPaymentAllocation> WithDetails(
        IQueryable<SupplierPaymentAllocation> query) =>
        query.Include(x => x.Account).Include(x => x.Payment)
            .ThenInclude(x => x.Invoice).ThenInclude(x => x.Supplier);

    private static SupplierPaymentAllocationResponse Map(
        SupplierPaymentAllocation item) =>
        new(item.Id, item.PurchasePaymentId,
            item.Payment.PurchaseInvoiceId,
            item.Payment.Invoice.SupplierId, item.Payment.Invoice.Supplier.Name,
            item.MoneyAccountId, item.Account.Name,
            item.Payment.Reference, item.Payment.PaymentDate,
            item.Payment.Amount, item.AllocatedUtc);
}
