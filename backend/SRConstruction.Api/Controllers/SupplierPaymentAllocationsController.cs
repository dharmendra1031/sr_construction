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
            page < 1 || pageSize is < 1 or > 100)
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

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRPayment:{request.PurchasePaymentId}", cancellationToken);
        await posting.LockAsync($"SRMoney:{request.MoneyAccountId}", cancellationToken);

        var payment = await db.PurchasePayments
            .Include(x => x.Allocation).Include(x => x.Reversal)
            .Include(x => x.Invoice).ThenInclude(x => x.Supplier)
            .FirstOrDefaultAsync(x => x.Id == request.PurchasePaymentId,
                cancellationToken);
        if (payment is null)
            return BadRequest("Purchase payment does not exist.");
        if (payment.Reversal is not null)
            return Conflict("Cannot allocate a reversed purchase payment.");
        if (payment.Allocation is not null)
            return Conflict("Purchase payment is already allocated.");

        var account = await db.MoneyAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.MoneyAccountId, cancellationToken);
        if (account is null)
            return BadRequest("Money account does not exist.");
        if (!account.IsActive)
            return Conflict("Money account is inactive.");
        if (payment.PaymentDate < account.OpeningDate)
            return Conflict("Payment date precedes account opening.");
        if ((payment.Method == "Cash" && account.Type != MoneyAccountType.Cash) ||
            (payment.Method == "BankTransfer" && account.Type != MoneyAccountType.Bank))
            return Conflict("Payment method does not match the account type.");

        var balances = await MoneyAccountBalance.ReadAsync(db, [account], cancellationToken);
        if (payment.Amount > balances[account.Id])
            return Conflict("Insufficient available cash/bank balance.");

        var allocation = new SupplierPaymentAllocation
        {
            PurchasePaymentId = payment.Id,
            MoneyAccountId = account.Id,
            AllocatedUtc = DateTime.UtcNow,
            AllocatedByUserId = userId.Value
        };
        db.SupplierPaymentAllocations.Add(allocation);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Purchase payment is already allocated.");
        }

        allocation.Payment = payment;
        allocation.Account = account;
        return CreatedAtAction(nameof(Get),
            new { id = allocation.Id }, Map(allocation));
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
