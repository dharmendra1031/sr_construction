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
[Route("api/money-transfers")]
public sealed class MoneyTransfersController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MoneyTransferResponse>>> List(
        [FromQuery] int? accountId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (accountId is <= 0 || page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid account filter or pagination.");

        var query = db.MoneyTransfers.AsNoTracking();
        if (accountId.HasValue)
            query = query.Where(x => x.FromAccountId == accountId.Value ||
                                     x.ToAccountId == accountId.Value);
        var total = await query.CountAsync(cancellationToken);
        var transfers = await WithAccounts(query)
            .OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<MoneyTransferResponse>(
            transfers.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MoneyTransferResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var item = await WithAccounts(db.MoneyTransfers.AsNoTracking())
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return item is null ? NotFound() : Ok(Map(item));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public async Task<ActionResult<MoneyTransferResponse>> Post(
        MoneyTransferRequest request, CancellationToken cancellationToken)
    {
        if (request.FromAccountId == request.ToAccountId ||
            request.TransferDate == default ||
            string.IsNullOrWhiteSpace(request.Reference) ||
            request.Amount != decimal.Round(request.Amount, 2))
            return BadRequest("Different accounts, reference, date and two-decimal amount are required.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        var reference = request.Reference.Trim().ToUpperInvariant();
        await posting.LockAsync($"SRMoneyTransferReference:{reference}", cancellationToken);

        // Deterministic lock order avoids deadlocks when funds move both ways.
        var first = Math.Min(request.FromAccountId, request.ToAccountId);
        var second = Math.Max(request.FromAccountId, request.ToAccountId);
        await posting.LockAsync($"SRMoney:{first}", cancellationToken);
        await posting.LockAsync($"SRMoney:{second}", cancellationToken);

        var accounts = await db.MoneyAccounts.AsNoTracking()
            .Where(x => x.Id == request.FromAccountId ||
                        x.Id == request.ToAccountId)
            .ToListAsync(cancellationToken);
        if (accounts.Count != 2)
            return BadRequest("Both accounts must exist.");

        var from = accounts.Single(x => x.Id == request.FromAccountId);
        var to = accounts.Single(x => x.Id == request.ToAccountId);
        if (!from.IsActive || !to.IsActive)
            return Conflict("Both accounts must be active.");
        if (request.TransferDate < from.OpeningDate ||
            request.TransferDate < to.OpeningDate)
            return Conflict("Transfer date cannot precede account opening.");

        var balances = await MoneyAccountBalance.ReadAsync(db, accounts, cancellationToken);
        if (request.Amount > balances[from.Id])
            return Conflict("Insufficient account balance.");

        if (await db.MoneyTransfers.AnyAsync(
                x => x.Reference == reference, cancellationToken))
            return Conflict("Transfer reference already exists.");

        var transfer = new MoneyTransfer
        {
            FromAccountId = from.Id, ToAccountId = to.Id,
            Reference = reference, TransferDate = request.TransferDate,
            Amount = request.Amount, Notes = request.Notes?.Trim() ?? "",
            PostedUtc = DateTime.UtcNow, PostedByUserId = userId.Value
        };
        db.MoneyTransfers.Add(transfer);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Transfer reference already exists.");
        }

        transfer.FromAccount = from;
        transfer.ToAccount = to;
        return CreatedAtAction(nameof(Get), new { id = transfer.Id }, Map(transfer));
    }

    private static IQueryable<MoneyTransfer> WithAccounts(
        IQueryable<MoneyTransfer> query) =>
        query.Include(x => x.FromAccount).Include(x => x.ToAccount);

    private static MoneyTransferResponse Map(MoneyTransfer transfer) =>
        new(transfer.Id, transfer.Reference, transfer.TransferDate,
            transfer.FromAccountId, transfer.FromAccount.Name,
            transfer.ToAccountId, transfer.ToAccount.Name,
            transfer.Amount, transfer.Notes, transfer.PostedUtc);
}
