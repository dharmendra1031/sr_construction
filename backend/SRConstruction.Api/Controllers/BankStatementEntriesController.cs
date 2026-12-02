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
        if (bankAccountId <= 0 || page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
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

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRMoney:{request.BankAccountId}", cancellationToken);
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
            await transaction.CommitAsync(cancellationToken);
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

    [Authorize(Roles = UserRoles.SupplierEditors)]
    [HttpPost("import")]
    public async Task<ActionResult<BankStatementImportResponse>> Import(
        BankStatementImportRequest request, CancellationToken cancellationToken)
    {
        if (request.Entries is not { Count: > 0 and <= 200 })
            return BadRequest("Import requires 1 to 200 statement lines.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRMoney:{request.BankAccountId}", cancellationToken);

        var account = await db.MoneyAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.BankAccountId, cancellationToken);
        if (account is null || account.Type != MoneyAccountType.Bank)
            return BadRequest("Select a bank account, not a cash account.");
        if (!account.IsActive)
            return Conflict("Cannot import into an inactive bank account.");

        var references = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<BankStatementEntry>(request.Entries.Count);
        foreach (var (line, index) in request.Entries.Select((line, i) => (line, i)))
        {
            var reference = line.Reference?.Trim().ToUpperInvariant() ?? "";
            if (line.TransactionDate == default ||
                line.TransactionDate < account.OpeningDate ||
                reference.Length is < 1 or > 100 ||
                (line.Description?.Length ?? 0) > 300 ||
                line.Direction is not ("In" or "Out") ||
                line.Amount <= 0 || line.Amount > 1000000000000m ||
                line.Amount != decimal.Round(line.Amount, 2))
                return BadRequest($"Invalid statement data at line {index + 2}.");

            if (!references.Add(reference))
                return Conflict($"Duplicate bank reference at line {index + 2}: {reference}.");

            entries.Add(new BankStatementEntry
            {
                BankAccountId = account.Id,
                TransactionDate = line.TransactionDate,
                Reference = reference,
                Description = line.Description?.Trim() ?? "",
                Direction = line.Direction,
                Amount = line.Amount,
                CreatedByUserId = userId.Value,
                CreatedUtc = DateTime.UtcNow
            });
        }

        if (await db.BankStatementEntries.AsNoTracking()
                .AnyAsync(x => x.BankAccountId == account.Id &&
                               references.Contains(x.Reference), cancellationToken))
            return Conflict("A bank reference already exists. No rows were imported.");

        db.BankStatementEntries.AddRange(entries);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            return Conflict("A bank reference already exists. No rows were imported.");
        }

        return StatusCode(201, new BankStatementImportResponse(account.Id, entries.Count));
    }

    [HttpGet("{id:int}/audit")]
    public async Task<ActionResult<PagedResult<BankStatementMatchAuditResponse>>> Audit(
        int id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid audit pagination.");
        if (!await db.BankStatementEntries.AnyAsync(x => x.Id == id, cancellationToken))
            return NotFound();

        var query = db.BankStatementMatchAudits.AsNoTracking()
            .Where(x => x.BankStatementEntryId == id);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new BankStatementMatchAuditResponse(x.Id, x.BankStatementEntryId,
                x.Action, x.SourceKind, x.SourceId, x.Reason,
                x.PerformedByUserId, x.PerformedUtc))
            .ToListAsync(cancellationToken);
        return Ok(new PagedResult<BankStatementMatchAuditResponse>(
            items, total, page, pageSize));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("{id:int}/unmatch")]
    public async Task<ActionResult<BankStatementEntryResponse>> Unmatch(
        int id, BankStatementUnmatchRequest request, CancellationToken cancellationToken)
    {
        var reason = request.Reason?.Trim() ?? "";
        if (reason.Length is < 5 or > 200)
            return BadRequest("Reason must be between 5 and 200 characters.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();

        var bankAccountId = await db.BankStatementEntries.AsNoTracking()
            .Where(x => x.Id == id).Select(x => (int?)x.BankAccountId)
            .FirstOrDefaultAsync(cancellationToken);
        if (bankAccountId is null) return NotFound();

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRMoney:{bankAccountId.Value}", cancellationToken);
        var entry = await db.BankStatementEntries.FirstOrDefaultAsync(
            x => x.Id == id, cancellationToken);
        if (entry is null) return NotFound();
        if (entry.MatchedSourceId is null || entry.MatchedSourceKind is null)
            return Conflict("Statement entry is not currently matched.");

        db.BankStatementMatchAudits.Add(new BankStatementMatchAudit
        {
            BankStatementEntryId = entry.Id,
            Action = "Unmatched",
            SourceKind = entry.MatchedSourceKind,
            SourceId = entry.MatchedSourceId.Value,
            Reason = reason,
            PerformedByUserId = userId.Value,
            PerformedUtc = DateTime.UtcNow
        });
        entry.MatchedSourceKind = null;
        entry.MatchedSourceId = null;
        entry.MatchedByUserId = null;
        entry.MatchedUtc = null;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(Map(entry));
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
        db.BankStatementMatchAudits.Add(new BankStatementMatchAudit
        {
            BankStatementEntryId = entry.Id,
            Action = "Matched",
            SourceKind = source.Kind,
            SourceId = source.SourceId,
            Reason = "Matched to verified book transaction",
            PerformedByUserId = userId.Value,
            PerformedUtc = entry.MatchedUtc.Value
        });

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

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 } ||
        (exception.InnerException?.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" &&
         exception.InnerException.Message.Contains("UNIQUE constraint failed", StringComparison.Ordinal));

    private Task<bool> IsBankAsync(int id, CancellationToken token) =>
        db.MoneyAccounts.AnyAsync(x => x.Id == id &&
            x.Type == MoneyAccountType.Bank, token);

    private static BankStatementEntryResponse Map(BankStatementEntry x) =>
        new(x.Id, x.BankAccountId, x.TransactionDate, x.Reference,
            x.Description, x.Direction, x.Amount, x.MatchedSourceId is not null,
            x.MatchedSourceKind, x.MatchedSourceId, x.MatchedUtc);
}
