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
[Route("api/money-accounts")]
public sealed class MoneyAccountsController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] MoneyAccountType? type, CancellationToken cancellationToken)
    {
        if (!type.HasValue || !Enum.IsDefined(type.Value)) return BadRequest("Select Cash or Bank.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        // Include inactive accounts, exactly as the existing dashboard and register do.
        var accounts = await db.MoneyAccounts.AsNoTracking().Where(x => x.Type == type.Value)
            .ToListAsync(cancellationToken);
        var balances = await MoneyAccountBalance.ReadAsync(db, accounts, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(new { Amount = balances.Values.Sum() });
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<MoneyAccountResponse>>> List(
        [FromQuery] MoneyAccountType? type, [FromQuery] string? search,
        [FromQuery] bool? active, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue ||
            (type.HasValue && !Enum.IsDefined(type.Value)))
            return BadRequest("Invalid filters or pagination.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var query = db.MoneyAccounts.AsNoTracking();
        if (type.HasValue)
            query = query.Where(x => x.Type == type.Value);
        if (active.HasValue)
            query = query.Where(x => x.IsActive == active.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) ||
                                     x.Name.Contains(term) ||
                                     x.BankName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var accounts = await query.OrderBy(x => x.Code).ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        var balances = await MoneyAccountBalance.ReadAsync(
            db, accounts, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(new PagedResult<MoneyAccountResponse>(
            accounts.Select(x => Map(x, balances[x.Id])).ToList(),
            total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MoneyAccountResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRMoney:{id}", cancellationToken);
        var account = await db.MoneyAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (account is null)
            return NotFound();
        var balances = await MoneyAccountBalance.ReadAsync(
            db, [account], cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(Map(account, balances[id]));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public async Task<ActionResult<MoneyAccountResponse>> Create(
        MoneyAccountRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Type) ||
            request.OpeningDate == default ||
            string.IsNullOrWhiteSpace(request.Name) ||
            request.OpeningBalance != decimal.Round(request.OpeningBalance, 2))
            return BadRequest("Valid type, name, opening date and two-decimal amount are required.");

        if (request.Type == MoneyAccountType.Bank &&
            (string.IsNullOrWhiteSpace(request.BankName) ||
             (request.AccountLast4.Length != 0 && request.AccountLast4.Length != 4)))
            return BadRequest("Bank name is required, with optional last four account digits.");

        if (request.Type == MoneyAccountType.Cash &&
            (!string.IsNullOrWhiteSpace(request.BankName) ||
             !string.IsNullOrWhiteSpace(request.AccountLast4)))
            return BadRequest("Cash accounts cannot contain bank details.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync("SRMasterMoneyAccount", cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Code))
            request.Code = await MasterCodes.NextAsync(db.MoneyAccounts.Select(x => x.Code), cancellationToken);
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.MoneyAccounts.AnyAsync(x => x.Code == code, cancellationToken))
            return Conflict("Account code already exists.");

        var normalizedName = request.Name.Trim().ToUpperInvariant();
        if (await db.MoneyAccounts.AnyAsync(x => x.Type == request.Type
            && x.Name.Trim().ToUpper() == normalizedName, cancellationToken))
            return Conflict("Account name already exists for this account type.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null)
            return Unauthorized();

        var account = new MoneyAccount
        {
            Code = code, Name = request.Name.Trim(), Type = request.Type,
            BankName = request.Type == MoneyAccountType.Bank
                ? request.BankName.Trim() : "",
            AccountLast4 = request.Type == MoneyAccountType.Bank
                ? request.AccountLast4 : "",
            OpeningDate = request.OpeningDate,
            OpeningBalance = request.OpeningBalance,
            CreatedByUserId = userId.Value,
            CreatedUtc = DateTime.UtcNow
        };
        db.MoneyAccounts.Add(account);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("Account code already exists.");
        }

        await transaction.CommitAsync(cancellationToken);
        return CreatedAtAction(nameof(Get),
            new { id = account.Id }, Map(account, account.OpeningBalance));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(
        int id, StatusRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRMoney:{id}", cancellationToken);
        var account = await db.MoneyAccounts.FindAsync([id], cancellationToken);
        if (account is null)
            return NotFound();
        account.IsActive = request.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    internal static MoneyAccountResponse Map(MoneyAccount item, decimal balance) =>
        new(item.Id, item.Code, item.Name, item.Type.ToString(),
            item.BankName, item.AccountLast4, item.OpeningDate,
            item.OpeningBalance, balance, item.IsActive, item.CreatedUtc);
}

internal static class MoneyAccountBalance
{
    internal static async Task<Dictionary<int, decimal>> ReadAsync(
        ConstructionDbContext db, IReadOnlyCollection<MoneyAccount> accounts,
        CancellationToken cancellationToken)
    {
        var ids = accounts.Select(x => x.Id).ToArray();
        var balances = accounts.ToDictionary(x => x.Id, x => x.OpeningBalance);
        if (ids.Length == 0)
            return balances;

        var transfers = await db.MoneyTransfers.AsNoTracking()
            .Where(x => ids.Contains(x.FromAccountId) ||
                        ids.Contains(x.ToAccountId))
            .Select(x => new { x.FromAccountId, x.ToAccountId, x.Amount })
            .ToListAsync(cancellationToken);

        foreach (var transfer in transfers)
        {
            if (balances.ContainsKey(transfer.FromAccountId))
                balances[transfer.FromAccountId] -= transfer.Amount;
            if (balances.ContainsKey(transfer.ToAccountId))
                balances[transfer.ToAccountId] += transfer.Amount;
        }
        var receipts = await db.CustomerReceipts.AsNoTracking()
            .Where(x => ids.Contains(x.MoneyAccountId) && x.Reversal == null)
            .GroupBy(x => x.MoneyAccountId)
            .Select(x => new { AccountId = x.Key, Amount = x.Sum(y => y.Amount) })
            .ToListAsync(cancellationToken);
        foreach (var receipt in receipts)
            balances[receipt.AccountId] += receipt.Amount;

        var payments = await db.SupplierPaymentAllocations.AsNoTracking()
            .Where(x => ids.Contains(x.MoneyAccountId) && x.Payment.Reversal == null)
            .GroupBy(x => x.MoneyAccountId)
            .Select(x => new { AccountId = x.Key,
                Amount = x.Sum(y => y.Payment.Amount) })
            .ToListAsync(cancellationToken);
        foreach (var payment in payments)
            balances[payment.AccountId] -= payment.Amount;

        var directCash = await db.CustomerCashEntries.AsNoTracking()
            .Where(x => ids.Contains(x.MoneyAccountId))
            .GroupBy(x => x.MoneyAccountId)
            .Select(x => new { AccountId = x.Key,
                Amount = x.Sum(y => y.Direction == "In" ? y.Amount : -y.Amount) })
            .ToListAsync(cancellationToken);
        foreach (var movement in directCash)
            balances[movement.AccountId] += movement.Amount;

        var supplierCash = await db.SupplierCashEntries.AsNoTracking()
            .Where(x => ids.Contains(x.MoneyAccountId))
            .GroupBy(x => x.MoneyAccountId)
            .Select(x => new { AccountId = x.Key,
                Amount = x.Sum(y => y.Direction == "In" ? y.Amount : -y.Amount) })
            .ToListAsync(cancellationToken);
        foreach (var movement in supplierCash)
            balances[movement.AccountId] += movement.Amount;

        return balances;
    }
}
