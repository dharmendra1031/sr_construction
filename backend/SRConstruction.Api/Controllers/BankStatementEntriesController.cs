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
[Route("api/bank-statement-entries")]
public sealed class BankStatementEntriesController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<BankStatementEntryResponse>>> List(
        [FromQuery] int bankAccountId, [FromQuery] bool unmatchedOnly = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (bankAccountId <= 0 || page < 1 || pageSize is < 1 or > 100)
            return BadRequest("A bank account and valid pagination are required.");

        if (!await IsBankAsync(bankAccountId, cancellationToken))
            return NotFound("Bank account does not exist.");

        var query = db.BankStatementEntries.AsNoTracking()
            .Where(x => x.BankAccountId == bankAccountId);
        if (unmatchedOnly)
            query = query.Where(x => x.MatchedSourceId == null);

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.TransactionDate)
            .ThenByDescending(x => x.Id).Skip((page - 1) * pageSize)
            .Take(pageSize).ToListAsync(cancellationToken);
        return Ok(new PagedResult<BankStatementEntryResponse>(
            rows.Select(Map).ToList(), total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<BankStatementEntryResponse>> Get(
        int id, CancellationToken cancellationToken)
    {
        var entry = await db.BankStatementEntries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        return entry is null ? NotFound() : Ok(Map(entry));
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost]
    public async Task<ActionResult<BankStatementEntryResponse>> Create(
        BankStatementEntryRequest request, CancellationToken cancellationToken)
    {
        if (request.TransactionDate == default ||
            string.IsNullOrWhiteSpace(request.Reference) ||
            request.Amount != decimal.Round(request.Amount, 2))
            return BadRequest("Date, statement reference and two-decimal amount are required.");

        var account = await db.MoneyAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.BankAccountId, cancellationToken);
        if (account is null || account.Type != MoneyAccountType.Bank)
            return BadRequest("Select a bank account, not a cash account.");
        if (!account.IsActive || request.TransactionDate < account.OpeningDate)
            return Conflict("Bank account is inactive or transaction predates opening.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();

        var entry = new BankStatementEntry
        {
            BankAccountId = account.Id,
            TransactionDate = request.TransactionDate,
            Reference = request.Reference.Trim().ToUpperInvariant(),
            Description = request.Description?.Trim() ?? "",
            Direction = request.Direction,
            Amount = request.Amount,
            CreatedByUserId = userId.Value,
            CreatedUtc = DateTime.UtcNow
        };
        db.BankStatementEntries.Add(entry);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 } ||
            (ex.InnerException?.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" &&
             ex.InnerException.Message.Contains("UNIQUE constraint failed", StringComparison.Ordinal)))
        {
            return Conflict("Statement reference already exists for this bank account.");
        }

        return CreatedAtAction(nameof(Get), new { id = entry.Id }, Map(entry));
    }

    [HttpGet("{id:int}/candidates")]
    public async Task<ActionResult<IReadOnlyList<BankBookCandidateResponse>>> Candidates(
        int id, CancellationToken cancellationToken)
    {
        var entry = await db.BankStatementEntries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entry is null) return NotFound();
        if (entry.MatchedSourceId is not null)
            return Conflict("Statement entry is already matched.");

        var matched = await db.BankStatementEntries.AsNoTracking()
            .Where(x => x.BankAccountId == entry.BankAccountId &&
                        x.MatchedSourceId != null)
            .Select(x => new { x.MatchedSourceKind, x.MatchedSourceId })
            .ToListAsync(cancellationToken);
        var used = matched.Select(x => (x.MatchedSourceKind!, x.MatchedSourceId!.Value))
            .ToHashSet();
        var entries = await BankBookEntries.ReadAsync(db, entry.BankAccountId,
            null, cancellationToken);

        return Ok(entries.Where(x => x.Date <= entry.TransactionDate &&
                x.Amount == entry.Amount &&
                x.Direction == entry.Direction &&
                !used.Contains((x.Kind, x.SourceId)))
            .OrderByDescending(x => x.Date).ThenBy(x => x.Kind).Take(100)
            .Select(x => new BankBookCandidateResponse(
                x.Kind, x.SourceId, x.Date, x.Reference, x.Direction, x.Amount))
            .ToList());
    }

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost("{id:int}/match")]
    public async Task<ActionResult<BankStatementEntryResponse>> Match(
        int id, BankStatementMatchRequest request, CancellationToken cancellationToken)
    {
        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();

        var bankAccountId = await db.BankStatementEntries.AsNoTracking()
            .Where(x => x.Id == id).Select(x => (int?)x.BankAccountId)
            .FirstOrDefaultAsync(cancellationToken);
        if (bankAccountId is null) return NotFound();

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRMoney:{bankAccountId.Value}", cancellationToken);

        var entry = await db.BankStatementEntries
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entry is null) return NotFound();
        if (entry.MatchedSourceId is not null)
            return Conflict("Statement entry is already matched.");

        var source = (await BankBookEntries.ReadAsync(db, entry.BankAccountId, null,
            cancellationToken)).FirstOrDefault(x =>
                x.Kind == request.SourceKind && x.SourceId == request.SourceId);
        if (source is null || source.Date > entry.TransactionDate ||
            source.Amount != entry.Amount ||
            source.Direction != entry.Direction)
            return Conflict("Bank account, amount or direction does not match the book transaction.");

        if (await db.BankStatementEntries.AnyAsync(x =>
                x.BankAccountId == entry.BankAccountId &&
                x.MatchedSourceKind == request.SourceKind &&
                x.MatchedSourceId == request.SourceId, cancellationToken))
            return Conflict("This book transaction is already matched.");

        entry.MatchedSourceKind = source.Kind;
        entry.MatchedSourceId = source.SourceId;
        entry.MatchedByUserId = userId.Value;
        entry.MatchedUtc = DateTime.UtcNow;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException { Number: 2601 or 2627 } ||
            (ex.InnerException?.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" &&
             ex.InnerException.Message.Contains("UNIQUE constraint failed", StringComparison.Ordinal)))
        {
            return Conflict("This book transaction is already matched.");
        }
        return Ok(Map(entry));
    }

    private Task<bool> IsBankAsync(int id, CancellationToken token) =>
        db.MoneyAccounts.AnyAsync(x => x.Id == id &&
            x.Type == MoneyAccountType.Bank, token);

    private static BankStatementEntryResponse Map(BankStatementEntry x) =>
        new(x.Id, x.BankAccountId, x.TransactionDate, x.Reference,
            x.Description, x.Direction, x.Amount, x.MatchedSourceId is not null,
            x.MatchedSourceKind, x.MatchedSourceId, x.MatchedUtc);
}
