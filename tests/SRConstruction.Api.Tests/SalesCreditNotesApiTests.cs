using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class SalesCreditNotesApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly ConstructionApiFactory _factory;

    public SalesCreditNotesApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task CreditNotesReduceIssuedRaBillAndCustomerLedger()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var (bill, customerId) = await CreateIssuedRaBill(admin);
        var response = await admin.PostAsJsonAsync("/api/sales-credit-notes",
            NewCredit(bill.Id, "Damaged work replacement", 300));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var credit = await response.Content.ReadFromJsonAsync<SalesCreditNoteResponse>();
        Assert.NotNull(credit);
        Assert.True(credit.Id > 0);
        Assert.Equal(300m, credit.Amount);
        Assert.Equal(customerId, credit.CustomerId);

        var billAfter = await admin.GetFromJsonAsync<RaBillResponse>(
            $"/api/ra-bills/{bill.Id}");
        Assert.NotNull(billAfter);
        Assert.Equal("Issued", billAfter.Status);
        Assert.Equal(300m, billAfter.CreditedAmount);
        Assert.Equal(bill.Amount - 300m, billAfter.OpenAmount);
        Assert.Equal(bill.Amount, billAfter.Amount);

        var ledger = await admin.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>(
            $"/api/customer-ledger?customerId={customerId}");
        Assert.NotNull(ledger);
        Assert.Equal(2, ledger.Total);
        Assert.Equal("RA Bill", ledger.Items[0].Type);
        Assert.Equal(bill.Amount, ledger.Items[0].Debit);
        Assert.Equal(bill.Amount, ledger.Items[0].Balance);
        Assert.Equal("Credit Note", ledger.Items[1].Type);
        Assert.Equal(300m, ledger.Items[1].Credit);
        Assert.Equal(bill.Amount - 300m, ledger.Items[1].Balance);

        var filtered = await admin.GetFromJsonAsync<PagedResult<SalesCreditNoteResponse>>(
            $"/api/sales-credit-notes?customerId={customerId}&raBillId={bill.Id}");
        Assert.NotNull(filtered);
        Assert.Equal(credit.Id, Assert.Single(filtered.Items).Id);
        var byId = await admin.GetFromJsonAsync<SalesCreditNoteResponse>(
            $"/api/sales-credit-notes/{credit.Id}");
        Assert.NotNull(byId);
        Assert.Equal(credit.Id, byId.Id);
    }

    [Fact]
    public async Task CannotCreditDraftOrOverCreditIssuedAmount()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var customerId = await CreateCustomer(admin);
        var projectId = await CreateProject(admin, customerId);
        var draft = await admin.PostAsJsonAsync("/api/ra-bills", Draft(projectId));
        var bill = await draft.Content.ReadFromJsonAsync<RaBillResponse>();
        Assert.NotNull(bill);

        var request = NewCredit(bill.Id, "Work correction", 100);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);

        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync($"/api/ra-bills/{bill.Id}/issue",
                new RaBillIssueRequest
                {
                    CustomerId = customerId, MeasurementVerified = true
                })).StatusCode);

        request.Amount = bill.Amount + 1;
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);
        request.Amount = 0;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);
        request.Amount = 1.001m;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);
        request.Amount = bill.Amount - 100;
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);

        var another = NewCredit(bill.Id, "Final correction", 101);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", another)).StatusCode);
        another.Amount = 100;
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", another)).StatusCode);

        var issued = await admin.GetFromJsonAsync<RaBillResponse>($"/api/ra-bills/{bill.Id}");
        Assert.NotNull(issued);
        Assert.Equal(0m, issued.OpenAmount);
    }

    [Fact]
    public async Task DuplicateCreditNumbersAndAccessAreValidated()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var (bill, customerId) = await CreateIssuedRaBill(admin);
        var request = NewCredit(bill.Id, "Correction", 25);

        using var manager = _factory.CreateAuthenticatedClient(UserRoles.ProjectManager);
        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync("/api/sales-credit-notes")).StatusCode);

        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);
        request.CreditNumber = request.CreditNumber.ToLowerInvariant();
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);
        request.CreditNumber = "ALT-" + request.CreditNumber;
        request.Reason = "  ";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/sales-credit-notes", request)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.GetAsync("/api/customer-ledger?customerId=0")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.GetAsync("/api/customer-ledger?customerId=99999999")).StatusCode);
        var firstPage = await admin.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>(
            $"/api/customer-ledger?customerId={customerId}&page=2&pageSize=1");
        Assert.NotNull(firstPage);
        Assert.Equal(2, firstPage.Total);
        Assert.Single(firstPage.Items);

        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/customer-ledger?customerId=1")).StatusCode);
    }

    private static SalesCreditNoteRequest NewCredit(int billId, string reason, decimal amount) =>
        new()
        {
            RaBillId = billId,
            CreditNumber = $"CR-{Interlocked.Increment(ref _sequence):D6}",
            CreditDate = new DateOnly(2026, 11, 14),
            Amount = amount,
            Reason = reason
        };

    private static async Task<(RaBillResponse Bill, int CustomerId)> CreateIssuedRaBill(
        HttpClient client)
    {
        var customerId = await CreateCustomer(client);
        var projectId = await CreateProject(client, customerId);
        var saved = await client.PostAsJsonAsync("/api/ra-bills", Draft(projectId));
        saved.EnsureSuccessStatusCode();
        var bill = await saved.Content.ReadFromJsonAsync<RaBillResponse>();
        Assert.NotNull(bill);
        var issue = await client.PostAsJsonAsync($"/api/ra-bills/{bill.Id}/issue",
            new RaBillIssueRequest
            {
                CustomerId = customerId, MeasurementVerified = true
            });
        Assert.Equal(HttpStatusCode.Created, issue.StatusCode);
        return (bill, customerId);
    }

    private static RaBillDraftRequest Draft(int projectId) => new()
    {
        ProjectId = projectId,
        BillNumber = $"RA-CR-{Interlocked.Increment(ref _sequence)}",
        BillDate = new DateOnly(2026, 11, 14),
        PeriodStart = new DateOnly(2026, 11, 1),
        PeriodEnd = new DateOnly(2026, 11, 14),
        Lines = [new()
        {
            Description = "Foundation casting", Unit = "m3",
            Quantity = 2, Rate = 500
        }]
    };

    private static async Task<int> CreateProject(HttpClient client, int customerId)
    {
        var id = Interlocked.Increment(ref _sequence);
        var response = await client.PostAsJsonAsync("/api/projects", new ProjectRequest
        {
            Code = $"CR-PROJ-{id}", Name = $"New Apartment {id}",
            CustomerId = customerId, Location = "Kanpur",
            ManagerName = "Engineer", ContractValue = 200000
        });
        response.EnsureSuccessStatusCode();
        var project = await response.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);
        return project.Id;
    }

    private static async Task<int> CreateCustomer(HttpClient client)
    {
        var id = Interlocked.Increment(ref _sequence);
        var response = await client.PostAsJsonAsync("/api/customers", new CustomerRequest
        {
            Code = $"CR-CUS-{id}", Name = $"Owner {id}",
            ContactName = "Accounts", City = "Kanpur"
        });
        response.EnsureSuccessStatusCode();
        var customer = await response.Content.ReadFromJsonAsync<CustomerResponse>();
        Assert.NotNull(customer);
        return customer.Id;
    }
}
