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
[Route("api/bank-reconciliation")]
public sealed class BankReconciliationController(
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<ActionResult<BankReconciliationSummaryResponse>> Summary(
        [FromQuery] int bankAccountId,
        CancellationToken cancellationToken)
    {
        if (bankAccountId <= 0)
            return BadRequest("Bank account is required.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRMoney:{bankAccountId}", cancellationToken);
        var account = await db.MoneyAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == bankAccountId &&
                x.Type == MoneyAccountType.Bank, cancellationToken);
        if (account is null)
            return NotFound("Bank account does not exist.");

        var closing = await db.BankStatementClosings.AsNoTracking()
            .Where(x => x.BankAccountId == bankAccountId)
            .OrderByDescending(x => x.ClosingDate).FirstOrDefaultAsync(cancellationToken);

        var through = closing?.ClosingDate;
        var statementQuery = db.BankStatementEntries.AsNoTracking()
            .Where(x => x.BankAccountId == bankAccountId);
        if (through.HasValue)
            statementQuery = statementQuery.Where(x => x.TransactionDate <= through.Value);
        var statements = await statementQuery.ToListAsync(cancellationToken);
        var book = await BankBookEntries.ReadAsync(db, bankAccountId, through,
            cancellationToken);
        var matched = statements.Where(x => x.MatchedSourceId.HasValue)
            .Select(x => (x.MatchedSourceKind!, x.MatchedSourceId!.Value))
            .ToHashSet();
        var bookBalance = account.OpeningBalance +
            book.Sum(x => x.MoneyIn - x.MoneyOut);
        var difference = closing is null ? (decimal?)null :
            closing.ClosingBalance - bookBalance;
        var unmatchedStatement = statements.Count(x => x.MatchedSourceId is null);
        var unmatchedBook = book.Count(x => !matched.Contains((x.Kind, x.SourceId)));

        await transaction.CommitAsync(cancellationToken);
        return Ok(new BankReconciliationSummaryResponse(
            bankAccountId, through, closing?.ClosingBalance,
            bookBalance, difference,
            statements.Count - unmatchedStatement, unmatchedStatement, unmatchedBook,
            closing is not null && difference == 0 &&
            unmatchedStatement == 0 && unmatchedBook == 0));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpPost("closings")]
    public async Task<ActionResult<BankStatementClosingResponse>> Close(
        BankStatementClosingRequest request, CancellationToken cancellationToken)
    {
        if (request.ClosingDate == default ||
            request.ClosingBalance != decimal.Round(request.ClosingBalance, 2))
            return BadRequest("Valid date and two-decimal closing balance are required.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await posting.LockAsync($"SRMoney:{request.BankAccountId}", cancellationToken);
        var account = await db.MoneyAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.BankAccountId &&
                x.Type == MoneyAccountType.Bank, cancellationToken);
        if (account is null)
            return BadRequest("Select a bank account, not a cash account.");
        if (!account.IsActive || request.ClosingDate < account.OpeningDate)
            return Conflict("Bank account is inactive or closing date predates opening.");

        var userId = StockPostingService.GetUserId(User);
        if (userId is null) return Unauthorized();

        var closing = new BankStatementClosing
        {
            BankAccountId = account.Id, ClosingDate = request.ClosingDate,
            ClosingBalance = request.ClosingBalance, RecordedUtc = DateTime.UtcNow,
            RecordedByUserId = userId.Value
        };
        db.BankStatementClosings.Add(closing);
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
            return Conflict("Closing balance already recorded for this account and date.");
        }

        return StatusCode(201, new BankStatementClosingResponse(closing.Id,
            closing.BankAccountId, closing.ClosingDate,
            closing.ClosingBalance, closing.RecordedUtc));
    }
}
