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

    private static BankStatementEntryRequest NewLine(int bankAccountId,
        string direction, decimal amount) => new()
    {
        BankAccountId = bankAccountId, Direction = direction, Amount = amount,
        TransactionDate = new DateOnly(2026, 11, 14),
        Reference = $"BANK-UTR-{Interlocked.Increment(ref _sequence):D6}",
        Description = "Actual statement line"
    };
}
