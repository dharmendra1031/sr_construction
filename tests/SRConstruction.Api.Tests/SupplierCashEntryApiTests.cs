using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class SupplierCashEntryApiTests
{
    [Fact]
    public async Task RetiredSupplierCashRejectsNewEntriesAndPreservesHistoricalBalances()
    {
        using var factory = new ConstructionApiFactory();
        using var client = factory.CreateAuthenticatedClient(UserRoles.Accountant);
        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers", new SupplierRequest { Name = "Direct supplier" });
        Assert.Equal(HttpStatusCode.Created, supplierResponse.StatusCode);
        var supplier = (await supplierResponse.Content.ReadFromJsonAsync<SupplierResponse>())!;
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Bank, 1000));
        var date = new DateOnly(2026, 11, 14);
        const string path = "/api/supplier-ledger";
        var entry = new
        {
            SupplierId = supplier.Id, MoneyAccountId = account.Id, Direction = "Out",
            EntryDate = date, Amount = 400, RequestId = Guid.NewGuid()
        };
        using var viewer = factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(path, entry)).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await client.PostAsJsonAsync(path, entry)).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await client.PostAsJsonAsync(path, entry with { Direction = "In" })).StatusCode);
        Assert.Equal(1000m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        // Seed entries that were posted by older releases, not via the retired API.
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
        var userId = db.Users.First(x => x.Role == UserRoles.Accountant).Id;
        db.SupplierCashEntries.AddRange(
            new SupplierCashEntry { SupplierId = supplier.Id, MoneyAccountId = account.Id, Direction = "Out",
                Amount = 400, EntryDate = date, RequestId = Guid.NewGuid(), PostedByUserId = userId, PostedUtc = new DateTime(2026, 11, 14, 8, 0, 0, DateTimeKind.Utc) },
            new SupplierCashEntry { SupplierId = supplier.Id, MoneyAccountId = account.Id, Direction = "In",
                Amount = 100, EntryDate = date, RequestId = Guid.NewGuid(), PostedByUserId = userId, PostedUtc = new DateTime(2026, 11, 14, 9, 0, 0, DateTimeKind.Utc) });
        await db.SaveChangesAsync();
        var ledger = (await client.GetFromJsonAsync<PagedResult<SupplierLedgerEntryResponse>>($"{path}?supplierId={supplier.Id}"))!;
        Assert.Equal(2, ledger.Total);
        Assert.All(ledger.Items, x => Assert.Null(x.PurchaseInvoiceId));
        Assert.Equal(100m, ledger.Items.Sum(x => x.CashIn));
        Assert.Equal(400m, ledger.Items.Sum(x => x.CashOut));
        Assert.Equal(-300m, ledger.Items.Last().Balance);
        var summary = Assert.Single((await client.GetFromJsonAsync<PagedResult<SupplierOutstandingResponse>>("/api/supplier-outstanding"))!.Items);
        Assert.Equal(-300m, summary.Outstanding);
        Assert.Equal(100m, summary.DirectCashIn);
        Assert.Equal(400m, summary.DirectCashOut);
        var report = Assert.Single((await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>("/api/outstanding-report?type=Supplier"))!.Items);
        Assert.Equal(-300m, report.Outstanding);
        Assert.Equal(0, report.OpenDocuments);
        Assert.Equal(0m, report.Paid);
        Assert.Equal(100m, report.DirectCashIn);
        Assert.Equal(400m, report.DirectCashOut);
        Assert.Equal(700m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        var day = (await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>($"/api/day-book?moneyAccountId={account.Id}"))!;
        Assert.Equal(2, day.Total);
        Assert.Equal(100m, day.Items.Sum(x => x.Debit));
        Assert.Equal(400m, day.Items.Sum(x => x.Credit));
        var dashboard = (await client.GetFromJsonAsync<DashboardActivityResponse>("/api/dashboard/activity"))!;
        Assert.Equal(100m, dashboard.MoneyIn);
        Assert.Equal(400m, dashboard.MoneyOut);
        var bank = await BankBookEntries.ReadAsync(db, account.Id, date, CancellationToken.None);
        Assert.Equal(2, bank.Count);
        Assert.All(bank, x => Assert.Equal("SupplierCash", x.Kind));
        Assert.Equal(100m, bank.Sum(x => x.MoneyIn));
        Assert.Equal(400m, bank.Sum(x => x.MoneyOut));
        Assert.Empty(db.PurchaseInvoices);
        Assert.Empty(db.PurchasePayments);
    }
}
