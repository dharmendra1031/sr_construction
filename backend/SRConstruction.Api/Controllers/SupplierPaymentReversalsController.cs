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
[Route("api/supplier-payment-reversals")]
public sealed class SupplierPaymentReversalsController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SupplierPaymentReversalResponse>>> List(
        [FromQuery] int? purchasePaymentId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (purchasePaymentId is <= 0 || page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid reversal filters.");

        var query = db.SupplierPaymentReversals.AsNoTracking();
        if (purchasePaymentId.HasValue)
            query = query.Where(x => x.PurchasePaymentId == purchasePaymentId.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await WithDetails(query).OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        return Ok(new PagedResult<SupplierPaymentReversalResponse>(
            items.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupplierPaymentReversalResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var item = await WithDetails(db.SupplierPaymentReversals.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return item is null ? NotFound() : Ok(Map(item));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("payment/{paymentId:int}")]
    public async Task<ActionResult<SupplierPaymentReversalResponse>> Reverse(
        int paymentId, SupplierPaymentReversalRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ReversalDate == default || string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest("Reversal date and reason are required.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var original = await db.PurchasePayments.AsNoTracking().Where(x => x.Id == paymentId)
            .Select(x => new { x.VoucherId }).FirstOrDefaultAsync(cancellationToken);
        if (original is null) return NotFound();
        if (original.VoucherId.HasValue) return Conflict("Reverse the complete payment voucher from its register.");
        var keys = await db.PurchasePayments.AsNoTracking().Where(x => x.Id == paymentId || x.VoucherId == paymentId)
            .Select(x => new { x.Id, x.PurchaseInvoiceId, AccountId = x.Allocation == null ? (int?)null : x.Allocation.MoneyAccountId }).ToListAsync(cancellationToken);
        var ids = keys.Select(x => x.Id).OrderBy(x => x).ToArray();
        var projects = await ProjectFinancialLock.ReceivedPurchaseProjectIdsAsync(db, keys.Select(x => x.PurchaseInvoiceId), cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await ProjectFinancialLock.LockProjectsAsync(posting, projects, cancellationToken);
        foreach (var id in keys.Select(x => x.PurchaseInvoiceId).Distinct().OrderBy(x => x))
            await posting.LockInvoiceAsync(id, cancellationToken);
        foreach (var id in ids) await posting.LockAsync($"SRPayment:{id}", cancellationToken);
        var accounts = keys.Where(x => x.AccountId.HasValue).Select(x => x.AccountId!.Value).Distinct().OrderBy(x => x).ToArray();
        foreach (var id in accounts) await posting.LockAsync($"SRMoney:{id}", cancellationToken);
        var payments = await db.PurchasePayments.Include(x => x.Reversal).Include(x => x.Allocation)
            .Where(x => ids.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        if (payments.Count != ids.Length || payments.Count == 0) return NotFound();
        if (await ProjectFinancialLock.AnyPurchaseClosedAsync(db, payments.Select(x => x.PurchaseInvoiceId), cancellationToken))
            return Conflict(ProjectFinancialLock.Message);
        if (payments.Any(x => x.Reversal != null)) return Conflict("Supplier payment is already reversed.");
        if (payments.Any(x => request.ReversalDate < x.PaymentDate)) return Conflict("Reversal date cannot precede the payment date.");
        if (payments.Any(x => x.Allocation?.MoneyAccountId != keys.Single(k => k.Id == x.Id).AccountId))
            return Conflict("Payment funding changed. Reload the voucher before reversing.");
        if (accounts.Length > 0 && !request.FundsRestoredConfirmed)
            return Conflict("Confirm that funds were restored or funding was recorded in error.");
        var now = DateTime.UtcNow;
        var reversals = payments.Select(payment => new SupplierPaymentReversal
        {
            PurchasePaymentId = payment.Id, Payment = payment, ReversalDate = request.ReversalDate,
            Reason = request.Reason.Trim(), FundsRestoredConfirmed = payment.Allocation != null,
            PostedUtc = now, PostedByUserId = userId.Value
        }).ToList();
        db.SupplierPaymentReversals.AddRange(reversals);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Supplier payment is already reversed.");
        }
        var reversal = reversals[0];
        return CreatedAtAction(nameof(Get), new { id = reversal.Id }, Map(reversal));
    }

    private static IQueryable<SupplierPaymentReversal> WithDetails(
        IQueryable<SupplierPaymentReversal> query) =>
        query.Include(x => x.Payment).ThenInclude(x => x.Allocation);

    private static SupplierPaymentReversalResponse Map(SupplierPaymentReversal item) =>
        new(item.Id, item.PurchasePaymentId, item.Payment.PurchaseInvoiceId,
            item.Payment.Allocation?.MoneyAccountId, item.Payment.Reference,
            item.Payment.Amount, item.ReversalDate, item.Reason,
            item.FundsRestoredConfirmed, item.PostedUtc);
}
