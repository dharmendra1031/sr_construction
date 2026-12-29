using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class CustomerCashEntryApiTests : IClassFixture<ConstructionApiFactory>
{
    private readonly ConstructionApiFactory _factory;
    public CustomerCashEntryApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task DirectCashInAndOutUpdateLedgerAccountDayBookAndNetOutstandingWithoutInvoice()
    {
        using var client = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        var customerResult = await client.PostAsJsonAsync("/api/customers", new CustomerRequest
        {
            Code = "CASH-CLIENT", Name = "Direct cash client"
        });
        Assert.Equal(HttpStatusCode.Created, customerResult.StatusCode);
        var customer = (await customerResult.Content.ReadFromJsonAsync<CustomerResponse>())!;
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 1000));
        var entry = new CustomerCashEntryRequest
        {
            CustomerId = customer.Id, MoneyAccountId = account.Id, Direction = "In",
            EntryDate = new DateOnly(2026, 11, 14), Amount = 400m, RequestId = Guid.NewGuid()
        };
        const string path = "/api/customer-ledger";
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(path, entry)).StatusCode);
        var receipt = await client.PostAsJsonAsync(path, entry);
        Assert.Equal(HttpStatusCode.Created, receipt.StatusCode);
        var posted = (await receipt.Content.ReadFromJsonAsync<CustomerCashEntryResponse>())!;
        var replay = await client.PostAsJsonAsync(path, entry);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(posted.Id, (await replay.Content.ReadFromJsonAsync<CustomerCashEntryResponse>())!.Id);
        entry.Amount = 401;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, entry)).StatusCode);
        Assert.Equal(1400m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);

        entry.RequestId = Guid.NewGuid(); entry.Direction = "Out"; entry.Amount = 1500;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, entry)).StatusCode);
        entry.Amount = 450;
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(path, entry)).StatusCode);
        Assert.Equal(950m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        var ledger = (await client.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>($"{path}?customerId={customer.Id}"))!;
        Assert.Equal(2, ledger.Total);
        Assert.All(ledger.Items, x => Assert.Null(x.RaBillId));
        Assert.Equal(400m, ledger.Items.Sum(x => x.CashIn));
        Assert.Equal(450m, ledger.Items.Sum(x => x.CashOut));
        Assert.Equal(50m, ledger.Items.Last().Balance);
        var report = (await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>("/api/outstanding-report?type=Customer&search=CASH-CLIENT"))!;
        var row = Assert.Single(report.Items);
        Assert.Equal(0, row.OpenDocuments);
        Assert.Equal(0m, row.Billed);
        Assert.Equal(400m, row.DirectCashIn);
        Assert.Equal(450m, row.DirectCashOut);
        Assert.Equal(50m, row.Outstanding);
        var day = (await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>($"/api/day-book?moneyAccountId={account.Id}"))!;
        Assert.Equal(2, day.Total);
        Assert.Equal(400m, day.Items.Sum(x => x.Debit));
        Assert.Equal(450m, day.Items.Sum(x => x.Credit));
        var bank=await MoneyAccountApiTests.Create(client,MoneyAccountApiTests.NewAccount(MoneyAccountType.Bank,100));
        Assert.Equal(HttpStatusCode.Created,(await client.PostAsJsonAsync("/api/money-transfers",MoneyAccountApiTests.NewTransfer(account.Id,bank.Id,100))).StatusCode);
        var dashboard=(await client.GetFromJsonAsync<DashboardActivityResponse>("/api/dashboard/activity"))!;
        Assert.Equal(new DateOnly(2026,11,1),dashboard.From);
        Assert.Equal(new DateOnly(2026,11,26),dashboard.To);
        Assert.Equal(400m,dashboard.MoneyIn);
        Assert.Equal(450m,dashboard.MoneyOut);
        Assert.Equal(26,dashboard.Days.Count);
        Assert.Equal(400m,dashboard.Days.Single(d=>d.Date==entry.EntryDate).MoneyIn);
        Assert.Equal(450m,dashboard.Days.Single(d=>d.Date==entry.EntryDate).MoneyOut);
        Assert.Empty(dashboard.Projects); // Direct customer entries are not a project allocation.
        Assert.Equal(2,dashboard.Recent.Count);
        Assert.Equal(HttpStatusCode.Forbidden,(await viewer.GetAsync("/api/dashboard/activity")).StatusCode);

    }

    [Fact]
    public async Task ProjectCashUpdatesProjectAndCustomerOnceAndRejectsOtherCustomer()
    {
        using var isolated = new ConstructionApiFactory();
        using var client = isolated.CreateAuthenticatedClient();
        var customerId = await ProjectClientTestData.CreateAsync(client, "Cash project client");
        var otherCustomer = await ProjectClientTestData.CreateAsync(client, "Other client");
        var projectRequest = new ProjectRequest { Name = "Direct cash project", CustomerId = customerId };
        var projectResult = await client.PostAsJsonAsync("/api/projects", projectRequest);
        Assert.Equal(HttpStatusCode.Created, projectResult.StatusCode);
        var project = (await projectResult.Content.ReadFromJsonAsync<ProjectResponse>())!;
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 1000));
        var entry = new CustomerCashEntryRequest
        {
            CustomerId = otherCustomer, ProjectId = project.Id, MoneyAccountId = account.Id,
            Direction = "In", Amount = 400m, EntryDate = new DateOnly(2026, 11, 14), RequestId = Guid.NewGuid()
        };
        const string path = "/api/customer-ledger";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, entry)).StatusCode);
        entry.CustomerId = customerId;
        var saved = await client.PostAsJsonAsync(path, entry);
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        Assert.Equal(project.Id, (await saved.Content.ReadFromJsonAsync<CustomerCashEntryResponse>())!.ProjectId);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(path, entry)).StatusCode);
        entry.ProjectId = null;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, entry)).StatusCode);
        entry.ProjectId = project.Id; entry.Direction = "Out"; entry.Amount = 50m; entry.RequestId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(path, entry)).StatusCode);
        var ledger = (await client.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>($"{path}?customerId={customerId}"))!;
        Assert.Equal(2, ledger.Total);
        Assert.All(ledger.Items, x => { Assert.Equal(project.Id, x.ProjectId); Assert.Null(x.RaBillId); });
        Assert.Equal(-350m, ledger.Items.Last().Balance);
        Assert.Equal(1350m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        var dashboard = (await client.GetFromJsonAsync<DashboardActivityResponse>("/api/dashboard/activity"))!;
        Assert.Equal(350m, Assert.Single(dashboard.Projects).NetReceipts);
        projectRequest.CustomerId = otherCustomer;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/projects/{project.Id}", projectRequest)).StatusCode);
    }
}
