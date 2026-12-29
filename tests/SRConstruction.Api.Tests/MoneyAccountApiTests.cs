using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class MoneyAccountApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly ConstructionApiFactory _factory;

    public MoneyAccountApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task CashAndBankAccountsHaveNumericIdsAndOpeningBalances()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var cash = await Create(admin, NewAccount(MoneyAccountType.Cash, 1500));
        var bank = await Create(admin, NewAccount(MoneyAccountType.Bank, 5000));
        Assert.True(cash.Id > 0);
        Assert.True(bank.Id > 0);
        Assert.Equal("Cash", cash.Type);
        Assert.Equal("Bank", bank.Type);
        Assert.Equal("1234", bank.AccountLast4);
        Assert.Equal("", cash.AccountLast4);
        Assert.Equal(1500m, cash.Balance);
        Assert.Equal(5000m, bank.OpeningBalance);

        var details = await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bank.Id}");
        Assert.NotNull(details);
        Assert.Equal(5000m, details.Balance);
        var cashList = await admin.GetFromJsonAsync<PagedResult<MoneyAccountResponse>>(
            $"/api/money-accounts?type=Cash&search={cash.Code}");
        Assert.NotNull(cashList);
        Assert.Equal(cash.Id, Assert.Single(cashList.Items).Id);
        var bankList = await admin.GetFromJsonAsync<PagedResult<MoneyAccountResponse>>(
            $"/api/money-accounts?type=Bank&search={bank.Code}");
        Assert.NotNull(bankList);
        Assert.Equal(bank.Id, Assert.Single(bankList.Items).Id);
    }

    [Fact]
    public async Task TransfersConserveBalanceAndCanOnlyMoveAvailableFunds()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var cash = await Create(admin, NewAccount(MoneyAccountType.Cash, 1000));
        var bank = await Create(admin, NewAccount(MoneyAccountType.Bank, 300));

        var transfer = NewTransfer(cash.Id, bank.Id, 250);
        var response = await admin.PostAsJsonAsync("/api/money-transfers", transfer);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await response.Content.ReadFromJsonAsync<MoneyTransferResponse>();
        Assert.NotNull(saved);
        Assert.True(saved.Id > 0);
        Assert.Equal(cash.Id, saved.FromAccountId);
        Assert.Equal(bank.Id, saved.ToAccountId);
        Assert.Equal(250m, saved.Amount);
        Assert.Equal(transfer.Reference, saved.Reference);

        var afterCash = await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cash.Id}");
        var afterBank = await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bank.Id}");
        Assert.NotNull(afterCash);
        Assert.NotNull(afterBank);
        Assert.Equal(750m, afterCash.Balance);
        Assert.Equal(550m, afterBank.Balance);
        Assert.Equal(1300m, afterCash.Balance + afterBank.Balance);

        var history = await admin.GetFromJsonAsync<PagedResult<MoneyTransferResponse>>(
            $"/api/money-transfers?accountId={cash.Id}");
        Assert.NotNull(history);
        Assert.Equal(saved.Id, Assert.Single(history.Items).Id);
        var byId = await admin.GetFromJsonAsync<MoneyTransferResponse>(
            $"/api/money-transfers/{saved.Id}");
        Assert.NotNull(byId);
        Assert.Equal(saved.Id, byId.Id);

        transfer.Reference = transfer.Reference.ToLowerInvariant();
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/money-transfers", transfer)).StatusCode);

        transfer.Reference = "ALT-" + transfer.Reference;
        transfer.Amount = 751;
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/money-transfers", transfer)).StatusCode);
        var afterFailed = await admin.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cash.Id}");
        Assert.NotNull(afterFailed);
        Assert.Equal(750m, afterFailed.Balance);
    }

    [Fact]
    public async Task AccountAndTransferValidationPreventsUnreconciledChanges()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var account = NewAccount(MoneyAccountType.Cash, 100);
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync("/api/money-accounts", account)).StatusCode);
        account.Code = account.Code.ToLowerInvariant();
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/money-accounts", account)).StatusCode);

        account.Code = "ALT-" + account.Code;
        account.OpeningBalance = 10.001m;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/money-accounts", account)).StatusCode);
        account.OpeningBalance = 10;
        account.BankName = "Not valid for cash";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/money-accounts", account)).StatusCode);

        var cash = await Create(admin, NewAccount(MoneyAccountType.Cash, 100));
        var bank = await Create(admin, NewAccount(MoneyAccountType.Bank, 50));
        var transfer = NewTransfer(cash.Id, bank.Id, 15);
        transfer.ToAccountId = transfer.FromAccountId;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/money-transfers", transfer)).StatusCode);
        transfer.ToAccountId = bank.Id;
        transfer.Amount = 1.001m;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/money-transfers", transfer)).StatusCode);
        transfer.Amount = 10;
        transfer.TransferDate = new DateOnly(2026, 10, 1);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/money-transfers", transfer)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent,
            (await admin.PatchAsJsonAsync($"/api/money-accounts/{bank.Id}/status",
                new StatusRequest { IsActive = false })).StatusCode);
        transfer.TransferDate = new DateOnly(2026, 11, 14);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/money-transfers", transfer)).StatusCode);
    }

    [Fact]
    public async Task OnlyAccountantOrAdminCanPostAndViewersCanRead()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var bank = await Create(admin, NewAccount(MoneyAccountType.Bank, 100));
        var cash = await Create(admin, NewAccount(MoneyAccountType.Cash, 100));

        var request = NewAccount(MoneyAccountType.Cash, 0);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        using var keeper = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/money-accounts", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await keeper.PostAsJsonAsync("/api/money-accounts", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await accountant.PostAsJsonAsync("/api/money-accounts", request)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync("/api/money-accounts?type=Cash")).StatusCode);

        var transfer = NewTransfer(bank.Id, cash.Id, 20);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await keeper.PostAsJsonAsync("/api/money-transfers", transfer)).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await accountant.PostAsJsonAsync("/api/money-transfers", transfer)).StatusCode);
        using var guest = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await guest.GetAsync("/api/money-transfers")).StatusCode);
    }

    internal static MoneyAccountRequest NewAccount(
        MoneyAccountType type, decimal openingBalance)
    {
        var id = Interlocked.Increment(ref _sequence);
        return new MoneyAccountRequest
        {
            Code = $"FIN-{id:D6}",
            Name = (type == MoneyAccountType.Cash ? "Office Cash " : "Company Bank ") + id,
            Type = type,
            BankName = type == MoneyAccountType.Bank ? "Test Bank" : "",
            AccountLast4 = type == MoneyAccountType.Bank ? "1234" : "",
            OpeningDate = new DateOnly(2026, 11, 1),
            OpeningBalance = openingBalance
        };
    }

    internal static MoneyTransferRequest NewTransfer(int from, int to, decimal amount) =>
        new()
        {
            FromAccountId = from, ToAccountId = to,
            Reference = $"TR-{Interlocked.Increment(ref _sequence):D6}",
            TransferDate = new DateOnly(2026, 11, 14),
            Amount = amount, Notes = "Internal cash management"
        };

    internal static async Task<MoneyAccountResponse> Create(
        HttpClient client, MoneyAccountRequest request)
    {
        var result = await client.PostAsJsonAsync("/api/money-accounts", request);
        result.EnsureSuccessStatusCode();
        var account = await result.Content.ReadFromJsonAsync<MoneyAccountResponse>();
        Assert.NotNull(account);
        return account;
    }
}
