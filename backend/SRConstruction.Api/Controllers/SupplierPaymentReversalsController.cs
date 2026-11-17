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
        if (purchasePaymentId is <= 0 || page < 1 || pageSize is < 1 or > 100)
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

        var invoiceId = await db.PurchasePayments.AsNoTracking()
            .Where(x => x.Id == paymentId)
            .Select(x => (int?)x.PurchaseInvoiceId)
            .FirstOrDefaultAsync(cancellationToken);
        if (invoiceId is null)
            return NotFound();

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockInvoiceAsync(invoiceId.Value, cancellationToken);
        await posting.LockAsync($"SRPayment:{paymentId}", cancellationToken);

        var payment = await db.PurchasePayments
            .Include(x => x.Reversal).Include(x => x.Allocation)
            .FirstOrDefaultAsync(x => x.Id == paymentId, cancellationToken);
        if (payment is null)
            return NotFound();
        if (payment.Reversal is not null)
            return Conflict("Supplier payment is already reversed.");
        if (request.ReversalDate < payment.PaymentDate)
            return Conflict("Reversal date cannot precede the payment date.");
        if (payment.Allocation is not null)
        {
            await posting.LockAsync(
                $"SRMoney:{payment.Allocation.MoneyAccountId}", cancellationToken);
            if (!request.FundsRestoredConfirmed)
                return Conflict("Confirm that funds were restored or funding was recorded in error.");
        }

        var reversal = new SupplierPaymentReversal
        {
            PurchasePaymentId = payment.Id,
            ReversalDate = request.ReversalDate,
            Reason = request.Reason.Trim(),
            FundsRestoredConfirmed = payment.Allocation is not null,
            PostedUtc = DateTime.UtcNow,
            PostedByUserId = userId.Value
        };
        db.SupplierPaymentReversals.Add(reversal);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Supplier payment is already reversed.");
        }

        reversal.Payment = payment;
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
