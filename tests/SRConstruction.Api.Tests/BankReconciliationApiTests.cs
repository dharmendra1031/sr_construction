using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class BankReconciliationApiTests : IClassFixture<ConstructionApiFactory>
{
    private readonly ConstructionApiFactory _factory;
    private static int _sequence;

    public BankReconciliationApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task ExactBankMatchDoesNotPostMoneyAndClosingBalanceReconciles()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var cash = await MoneyAccountApiTests.Create(admin,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 500));
        var bank = await MoneyAccountApiTests.Create(admin,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Bank, 500));
        var posted = await admin.PostAsJsonAsync("/api/money-transfers",
            MoneyAccountApiTests.NewTransfer(cash.Id, bank.Id, 120));
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var transfer = await posted.Content.ReadFromJsonAsync<MoneyTransferResponse>();
        Assert.NotNull(transfer);
        var before = await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bank.Id}");
        Assert.Equal(620m, before!.Balance);

        var statement = NewLine(bank.Id, "In", 120);
        var entryResponse = await admin.PostAsJsonAsync(
            "/api/bank-statement-entries", statement);
        Assert.Equal(HttpStatusCode.Created, entryResponse.StatusCode);
        var entry = await entryResponse.Content.ReadFromJsonAsync<BankStatementEntryResponse>();
        Assert.NotNull(entry);
        Assert.True(entry.Id > 0);
        Assert.False(entry.IsMatched);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/bank-statement-entries", statement)).StatusCode);

        var candidates = await admin.GetFromJsonAsync<List<BankBookCandidateResponse>>(
            $"/api/bank-statement-entries/{entry.Id}/candidates");
        Assert.NotNull(candidates);
        Assert.Contains(candidates, x => x.SourceKind == "TransferIn" &&
            x.SourceId == transfer.Id && x.Amount == 120m);

        var match = await admin.PostAsJsonAsync(
            $"/api/bank-statement-entries/{entry.Id}/match",
            new BankStatementMatchRequest
            {
                SourceKind = "TransferIn", SourceId = transfer.Id
            });
        Assert.Equal(HttpStatusCode.OK, match.StatusCode);
        Assert.True((await match.Content.ReadFromJsonAsync<BankStatementEntryResponse>())!.IsMatched);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync($"/api/bank-statement-entries/{entry.Id}/match",
                new BankStatementMatchRequest
                {
                    SourceKind = "TransferIn", SourceId = transfer.Id
                })).StatusCode);

        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        using var anonymous = _factory.CreateClient();
        var close = new BankStatementClosingRequest
        {
            BankAccountId = bank.Id, ClosingDate = new DateOnly(2026, 11, 14),
            ClosingBalance = 620
        };
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsJsonAsync("/api/bank-reconciliation/closings", close))
                .StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/bank-statement-entries",
                NewLine(bank.Id, "In", 1))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync("/api/bank-reconciliation/closings", close))
                .StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync("/api/bank-reconciliation/closings", close))
                .StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/bank-reconciliation/closings", close))
                .StatusCode);

        var summary = await admin.GetFromJsonAsync<BankReconciliationSummaryResponse>(
            $"/api/bank-reconciliation/summary?bankAccountId={bank.Id}");
        Assert.NotNull(summary);
        Assert.Equal(620m, summary.BookBalance);
        Assert.Equal(620m, summary.StatementBalance);
        Assert.Equal(0m, summary.Difference);
        Assert.Equal(1, summary.MatchedEntries);
        Assert.Equal(0, summary.UnmatchedBookEntries);
        Assert.Equal(0, summary.UnmatchedStatementEntries);
        Assert.True(summary.IsReconciled);
        Assert.Equal(620m, (await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bank.Id}"))!.Balance);
    }

    [Fact]
    public async Task WrongDirectionAmountAndDoubleMatchAreRejected()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var cash = await MoneyAccountApiTests.Create(admin,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 200));
        var bank = await MoneyAccountApiTests.Create(admin,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Bank, 0));
        var transferResponse = await admin.PostAsJsonAsync("/api/money-transfers",
            MoneyAccountApiTests.NewTransfer(cash.Id, bank.Id, 80));
        transferResponse.EnsureSuccessStatusCode();
        var transfer = (await transferResponse.Content.ReadFromJsonAsync<MoneyTransferResponse>())!;
        var wrong = await admin.PostAsJsonAsync("/api/bank-statement-entries",
            NewLine(bank.Id, "Out", 80));
        wrong.EnsureSuccessStatusCode();
        var wrongEntry = (await wrong.Content.ReadFromJsonAsync<BankStatementEntryResponse>())!;
        var match = new BankStatementMatchRequest
        {
            SourceKind = "TransferIn", SourceId = transfer.Id
        };
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(
                $"/api/bank-statement-entries/{wrongEntry.Id}/match", match)).StatusCode);

        var wrongAmount = await admin.PostAsJsonAsync("/api/bank-statement-entries",
            NewLine(bank.Id, "In", 70));
        wrongAmount.EnsureSuccessStatusCode();
        var incorrect = (await wrongAmount.Content.ReadFromJsonAsync<BankStatementEntryResponse>())!;
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(
                $"/api/bank-statement-entries/{incorrect.Id}/match", match)).StatusCode);

        var correct = await admin.PostAsJsonAsync("/api/bank-statement-entries",
            NewLine(bank.Id, "In", 80));
        correct.EnsureSuccessStatusCode();
        var first = (await correct.Content.ReadFromJsonAsync<BankStatementEntryResponse>())!;
        Assert.Equal(HttpStatusCode.OK,
            (await admin.PostAsJsonAsync(
                $"/api/bank-statement-entries/{first.Id}/match", match)).StatusCode);

        var second = await admin.PostAsJsonAsync("/api/bank-statement-entries",
            NewLine(bank.Id, "In", 80));
        second.EnsureSuccessStatusCode();
        var duplicate = (await second.Content.ReadFromJsonAsync<BankStatementEntryResponse>())!;
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(
                $"/api/bank-statement-entries/{duplicate.Id}/match", match)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/bank-statement-entries",
                NewLine(cash.Id, "In", 80))).StatusCode);
        Assert.Equal(80m, (await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bank.Id}"))!.Balance);
        var summary = await admin.GetFromJsonAsync<BankReconciliationSummaryResponse>(
            $"/api/bank-reconciliation/summary?bankAccountId={bank.Id}");
        Assert.NotNull(summary);
        Assert.False(summary.IsReconciled);
        Assert.Equal(3, summary.UnmatchedStatementEntries);
    }

    [Fact]
    public async Task CsvImportRejectsEntireBatchWhenDuplicateOrInvalid()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        var bank = await MoneyAccountApiTests.Create(admin,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Bank, 500));
        var request = new BankStatementImportRequest
        {
            BankAccountId = bank.Id,
            Entries =
            [
                NewImportLine("CSV-" + Interlocked.Increment(ref _sequence), 125),
                NewImportLine("CSV-" + Interlocked.Increment(ref _sequence), 75)
            ]
        };
        const string importUrl = "/api/bank-statement-entries/import";
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync(importUrl, request)).StatusCode);

        var imported = await accountant.PostAsJsonAsync(importUrl, request);
        Assert.Equal(HttpStatusCode.Created, imported.StatusCode);
        var result = await imported.Content.ReadFromJsonAsync<BankStatementImportResponse>();
        Assert.Equal(2, result!.ImportedCount);
        Assert.Equal(bank.Id, result.BankAccountId);

        var good = NewImportLine("CSV-" + Interlocked.Increment(ref _sequence), 60);
        request.Entries = [good, request.Entries[0]];
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(importUrl, request)).StatusCode);
        request.Entries = [good, good];
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(importUrl, request)).StatusCode);
        var invalid = NewImportLine("CSV-INVALID", 10);
        invalid.TransactionDate = new DateOnly(2026, 10, 30);
        request.Entries = [good, invalid];
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync(importUrl, request)).StatusCode);

        var rows = await admin.GetFromJsonAsync<PagedResult<BankStatementEntryResponse>>(
            $"/api/bank-statement-entries?bankAccountId={bank.Id}");
        Assert.Equal(2, rows!.Total);
        Assert.DoesNotContain(rows.Items, row => row.Reference == good.Reference);
        Assert.Equal(500m, (await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bank.Id}"))!.Balance);
    }

    [Fact]
    public async Task AdminUnmatchKeepsAuditAndAllowsReMatchWithoutPostingMoney()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        var cash = await MoneyAccountApiTests.Create(admin,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 200));
        var bank = await MoneyAccountApiTests.Create(admin,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Bank, 100));
        var posted = await admin.PostAsJsonAsync("/api/money-transfers",
            MoneyAccountApiTests.NewTransfer(cash.Id, bank.Id, 80));
        posted.EnsureSuccessStatusCode();
        var transfer = (await posted.Content.ReadFromJsonAsync<MoneyTransferResponse>())!;
        var created = await admin.PostAsJsonAsync("/api/bank-statement-entries",
            NewLine(bank.Id, "In", 80));
        created.EnsureSuccessStatusCode();
        var entry = (await created.Content.ReadFromJsonAsync<BankStatementEntryResponse>())!;
        var matchUrl = $"/api/bank-statement-entries/{entry.Id}/match";
        var unmatchUrl = $"/api/bank-statement-entries/{entry.Id}/unmatch";
        var auditUrl = $"/api/bank-statement-entries/{entry.Id}/audit";
        var match = new BankStatementMatchRequest
        {
            SourceKind = "TransferIn", SourceId = transfer.Id
        };
        Assert.Equal(HttpStatusCode.OK,
            (await admin.PostAsJsonAsync(matchUrl, match)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsJsonAsync(unmatchUrl,
                new BankStatementUnmatchRequest { Reason = "Wrong book match" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync(unmatchUrl,
                new BankStatementUnmatchRequest { Reason = "Wrong book match" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync(unmatchUrl,
                new BankStatementUnmatchRequest { Reason = "bad" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await admin.PostAsJsonAsync(unmatchUrl,
                new BankStatementUnmatchRequest { Reason = "Incorrect book match" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(unmatchUrl,
                new BankStatementUnmatchRequest { Reason = "Already unmatched" })).StatusCode);
        var entryAfter = await admin.GetFromJsonAsync<BankStatementEntryResponse>(
            $"/api/bank-statement-entries/{entry.Id}");
        Assert.False(entryAfter!.IsMatched);
        Assert.Null(entryAfter.MatchedSourceId);

        var history = await viewer.GetFromJsonAsync<PagedResult<BankStatementMatchAuditResponse>>(
            auditUrl);
        Assert.Equal(2, history!.Total);
        Assert.Equal("Unmatched", history.Items[0].Action);
        Assert.Equal("Incorrect book match", history.Items[0].Reason);
        Assert.Equal("Matched", history.Items[1].Action);
        Assert.All(history.Items, action => Assert.Equal(transfer.Id, action.SourceId));
        Assert.Equal(180m, (await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bank.Id}"))!.Balance);

        Assert.Equal(HttpStatusCode.OK,
            (await accountant.PostAsJsonAsync(matchUrl, match)).StatusCode);
        var updated = await admin.GetFromJsonAsync<PagedResult<BankStatementMatchAuditResponse>>(
            auditUrl);
        Assert.Equal(3, updated!.Total);
        Assert.Equal("Matched", updated.Items[0].Action);
        Assert.Equal(180m, (await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bank.Id}"))!.Balance);
    }

    private static BankStatementImportLineRequest NewImportLine(
        string reference, decimal amount) => new()
    {
        TransactionDate = new DateOnly(2026, 11, 14),
        Reference = reference, Description = "Imported statement",
        Direction = "In", Amount = amount
    };

    private static BankStatementEntryRequest NewLine(int bankAccountId,
        string direction, decimal amount) => new()
    {
        BankAccountId = bankAccountId, Direction = direction, Amount = amount,
        TransactionDate = new DateOnly(2026, 11, 14),
        Reference = $"BANK-UTR-{Interlocked.Increment(ref _sequence):D6}",
        Description = "Actual statement line"
    };
}
