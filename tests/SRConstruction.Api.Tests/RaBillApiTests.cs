using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class RaBillApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly ConstructionApiFactory _factory;

    public RaBillApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task DraftStoresProjectMeasurementsAndServerCalculatedAmount()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var projectId = await CreateProject(client);
        var request = NewDraft(projectId);
        request.Lines[0].Description = null;
        request.Lines[1].Description = " ";
        request.Lines[0].Quantity = 12.500m;
        request.Lines[0].Rate = 410.25m;
        request.Lines[1].Quantity = 2;
        request.Lines[1].Rate = 100;

        var response = await client.PostAsJsonAsync("/api/ra-bills", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var bill = await response.Content.ReadFromJsonAsync<RaBillResponse>();
        Assert.NotNull(bill);
        Assert.True(bill.Id > 0);
        Assert.Equal("Draft", bill.Status);
        Assert.Equal(5328.13m, bill.Amount);
        Assert.Equal(2, bill.Lines.Count);
        Assert.All(bill.Lines, line => Assert.True(line.Id > 0));
        Assert.All(bill.Lines, line => Assert.Empty(line.Description));
        Assert.Equal(projectId, bill.ProjectId);

        var detail = await client.GetFromJsonAsync<RaBillResponse>(
            $"/api/ra-bills/{bill.Id}");
        Assert.NotNull(detail);
        Assert.Equal(5328.13m, detail.Amount);
        var listing = await client.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/ra-bills?projectId={projectId}&search={bill.BillNumber}");
        Assert.NotNull(listing);
        Assert.Equal(bill.Id, Assert.Single(listing.Items).Id);
    }

    [Fact]
    public async Task OperationalCompletionPermitsPendingRaBillAndFinalBilling()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var projectId = await CreateProject(admin);
        var draft = await admin.PostAsJsonAsync("/api/ra-bills", NewDraft(projectId));
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);
        var status = new StatusRequest { IsActive = false };
        Assert.Equal(HttpStatusCode.NoContent,
            (await admin.PatchAsJsonAsync($"/api/projects/{projectId}/status", status)).StatusCode);
        Assert.False((await admin.GetFromJsonAsync<ProjectResponse>($"/api/projects/{projectId}"))!.IsActive);
        var bill = (await draft.Content.ReadFromJsonAsync<RaBillResponse>())!;
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync($"/api/ra-bills/{bill.Id}/issue",
                new RaBillIssueRequest { MeasurementVerified = true })).StatusCode);
        var finalDraft = await admin.PostAsJsonAsync("/api/ra-bills", NewDraft(projectId));
        Assert.Equal(HttpStatusCode.Created, finalDraft.StatusCode);
        var finalBill = (await finalDraft.Content.ReadFromJsonAsync<RaBillResponse>())!;
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync($"/api/ra-bills/{finalBill.Id}/issue",
                new RaBillIssueRequest { MeasurementVerified = true })).StatusCode);
    }

    [Fact]
    public async Task DuplicateProjectBillNumberIsRejected()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var projectId = await CreateProject(client);
        var request = NewDraft(projectId);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        request.BillNumber = request.BillNumber.ToLowerInvariant();

        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
    }

    [Fact]
    public async Task DraftRejectsInvalidDatesAndMeasurements()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var projectId = await CreateProject(client);
        var request = NewDraft(projectId);

        request.PeriodStart = request.PeriodEnd.AddDays(1);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        request.PeriodStart = request.PeriodEnd.AddDays(-10);

        request.Lines[0].Quantity = 0;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        request.Lines[0].Quantity = 2.0001m;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        request.Lines[0].Quantity = 2;

        request.Lines[0].Rate = -1;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        request.Lines[0].Rate = 10.123m;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        request.Lines[0].Rate = 100;

        request.Lines.Clear();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
    }

    [Fact]
    public async Task ProjectManagerCanDraftButViewerAndAccountantCannot()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var projectId = await CreateProject(admin);
        var request = NewDraft(projectId);

        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync("/api/ra-bills")).StatusCode);

        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);

        using var manager = _factory.CreateAuthenticatedClient(UserRoles.ProjectManager);
        Assert.Equal(HttpStatusCode.Created,
            (await manager.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
    }

    [Fact]
    public async Task MissingProjectsCannotBeBilledAndCompletedProjectsCanBeBilled()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var projectId = await CreateProject(client);
        var request = NewDraft(projectId);
        request.ProjectId = 99999999;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);

        request.ProjectId = projectId;
        await client.PatchAsJsonAsync($"/api/projects/{projectId}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
    }


    [Fact]
    public async Task AdminIssuesDraftOnceAgainstExplicitCustomer()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var customerId = await CreateCustomer(admin);
        var projectId = await CreateProject(admin, customerId);
        var draft = await admin.PostAsJsonAsync("/api/ra-bills", NewDraft(projectId));
        draft.EnsureSuccessStatusCode();
        var bill = await draft.Content.ReadFromJsonAsync<RaBillResponse>();
        Assert.NotNull(bill);

        var historyBefore = await admin.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/sales-history?projectId={projectId}");
        Assert.NotNull(historyBefore);
        Assert.Empty(historyBefore.Items);

        var response = await admin.PostAsJsonAsync($"/api/ra-bills/{bill.Id}/issue",
            new RaBillIssueRequest { CustomerId = customerId, MeasurementVerified = true });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var issue = await response.Content.ReadFromJsonAsync<RaBillIssueResponse>();
        Assert.NotNull(issue);
        Assert.True(issue.Id > 0);
        Assert.Equal(customerId, issue.CustomerId);
        Assert.Equal(bill.Amount, issue.Amount);
        Assert.Equal((await admin.GetFromJsonAsync<CustomerResponse>($"/api/customers/{customerId}"))!.Name, issue.CustomerName);

        var saved = await admin.GetFromJsonAsync<RaBillResponse>($"/api/ra-bills/{bill.Id}");
        Assert.NotNull(saved);
        Assert.Equal("Issued", saved.Status);
        Assert.Equal(customerId, saved.CustomerId);
        Assert.Equal(issue.CustomerName, saved.IssuedCustomerName);
        Assert.NotNull(saved.IssuedUtc);

        var history = await admin.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/sales-history?customerId={customerId}&projectId={projectId}");
        Assert.NotNull(history);
        Assert.Equal(bill.Id, Assert.Single(history.Items).Id);
        Assert.Equal("Issued", history.Items[0].Status);

        var repeated = await admin.PostAsJsonAsync($"/api/ra-bills/{bill.Id}/issue",
            new RaBillIssueRequest { CustomerId = customerId, MeasurementVerified = true });
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);

        var receipt = await admin.GetFromJsonAsync<RaBillIssueResponse>(
            $"/api/ra-bills/issues/{issue.Id}");
        Assert.NotNull(receipt);
        Assert.Equal(issue.Amount, receipt.Amount);

        var customer = await admin.GetFromJsonAsync<CustomerResponse>(
            $"/api/customers/{customerId}");
        Assert.NotNull(customer);
        Assert.Null(customer.ReceivableBalance); // Customer ledger not implemented.
    }

    [Fact]
    public async Task IssuingRequiresAdminVerifiedMeasurementsAndPositiveAmount()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var customerId = await CreateCustomer(admin);
        var projectId = await CreateProject(admin, customerId);
        var billResponse = await admin.PostAsJsonAsync("/api/ra-bills", NewDraft(projectId));
        var bill = await billResponse.Content.ReadFromJsonAsync<RaBillResponse>();
        Assert.NotNull(bill);
        var issueUrl = $"/api/ra-bills/{bill.Id}/issue";
        var request = new RaBillIssueRequest
        {
            CustomerId = customerId, MeasurementVerified = true
        };

        using var manager = _factory.CreateAuthenticatedClient(UserRoles.ProjectManager);
        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.PostAsJsonAsync(issueUrl, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsJsonAsync(issueUrl, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync(issueUrl, request)).StatusCode);

        request.MeasurementVerified = false;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync(issueUrl, request)).StatusCode);
        request.MeasurementVerified = true;
        request.CustomerId = 99999999;
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(issueUrl, request)).StatusCode);
        request.CustomerId = customerId;

        await admin.PatchAsJsonAsync($"/api/customers/{customerId}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(issueUrl, request)).StatusCode);

        await admin.PatchAsJsonAsync($"/api/customers/{customerId}/status",
            new StatusRequest { IsActive = true });
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync(issueUrl, request)).StatusCode);

        var zeroBill = NewDraft(projectId);
        zeroBill.Lines.ForEach(x => x.Rate = 0);
        var zeroResponse = await admin.PostAsJsonAsync("/api/ra-bills", zeroBill);
        zeroResponse.EnsureSuccessStatusCode();
        var zero = await zeroResponse.Content.ReadFromJsonAsync<RaBillResponse>();
        Assert.NotNull(zero);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync($"/api/ra-bills/{zero.Id}/issue", request))
                .StatusCode);
    }

    [Fact]
    public async Task IssuedHistoryFiltersDateAndCustomer()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var customerId = await CreateCustomer(admin);
        var projectId = await CreateProject(admin, customerId);
        var created = await admin.PostAsJsonAsync("/api/ra-bills", NewDraft(projectId));
        var bill = await created.Content.ReadFromJsonAsync<RaBillResponse>();
        Assert.NotNull(bill);
        var request = new RaBillIssueRequest
        {
            CustomerId = customerId, MeasurementVerified = true
        };
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync($"/api/ra-bills/{bill.Id}/issue", request))
                .StatusCode);

        var history = await admin.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/sales-history?customerId={customerId}&fromDate=2026-11-14&toDate=2026-11-14&search={bill.BillNumber}");
        Assert.NotNull(history);
        Assert.Equal(bill.Id, Assert.Single(history.Items).Id);
        Assert.Equal(1, history.Total);

        var empty = await admin.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/sales-history?projectId={projectId}&fromDate=2026-11-15");
        Assert.NotNull(empty);
        Assert.Empty(empty.Items);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.GetAsync(
                "/api/sales-history?fromDate=2026-11-15&toDate=2026-11-01"))
                .StatusCode);

        using var guest = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await guest.GetAsync("/api/sales-history")).StatusCode);
    }

    [Fact]
    public async Task DirectIssueIsAtomicUsesProjectClientAndIsVisibleInSalesHistory()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var customerId = await CreateCustomer(admin);
        var projectId = await CreateProject(admin, customerId);
        var request = NewDraft(projectId);
        request.IssueNow = true;
        request.MeasurementVerified = true;
        request.ExpectedCustomerId = customerId;
        request.Lines[0].Quantity = 12.5m;
        request.Lines[0].Rate = 410.25m;
        request.Lines[1].Quantity = 2;
        request.Lines[1].Rate = 100;

        var response = await admin.PostAsJsonAsync("/api/ra-bills", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var bill = (await response.Content.ReadFromJsonAsync<RaBillResponse>())!;
        Assert.Equal("Issued", bill.Status);
        Assert.Equal(customerId, bill.CustomerId);
        Assert.Equal(5328.13m, bill.Amount);
        Assert.Equal(bill.Amount, bill.OpenAmount);
        Assert.NotNull(bill.IssuedUtc);

        var history = (await admin.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/sales-history?projectId={projectId}"))!;
        Assert.Equal(bill.Id, Assert.Single(history.Items).Id);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync($"/api/ra-bills/{bill.Id}/issue",
                new RaBillIssueRequest { MeasurementVerified = true })).StatusCode);
        var list = (await admin.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/ra-bills?projectId={projectId}"))!;
        Assert.Single(list.Items);
    }

    [Fact]
    public async Task RejectedDirectIssueNeverLeavesADraftOrReceivable()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var customerId = await CreateCustomer(admin);
        var projectId = await CreateProject(admin, customerId);
        var request = NewDraft(projectId);
        request.IssueNow = true;
        request.ExpectedCustomerId = customerId;
        using var manager = _factory.CreateAuthenticatedClient(UserRoles.ProjectManager);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);

        request.MeasurementVerified = true;
        request.ExpectedCustomerId = 99999999;
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        request.ExpectedCustomerId = customerId;
        request.Lines.ForEach(x => x.Rate = 0);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
        var bills = (await admin.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/ra-bills?projectId={projectId}"))!;
        Assert.Empty(bills.Items);
        var history = (await admin.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/sales-history?projectId={projectId}"))!;
        Assert.Empty(history.Items);
    }

    private static async Task<int> CreateCustomer(HttpClient client)
    {
        var sequence = Interlocked.Increment(ref _sequence);
        var response = await client.PostAsJsonAsync("/api/customers",
            new CustomerRequest
            {
                Code = $"RA-CUS-{sequence}", Name = $"Construction Owner {sequence}",
                ContactName = "Accounts", City = "Kanpur"
            });
        response.EnsureSuccessStatusCode();
        var customer = await response.Content.ReadFromJsonAsync<CustomerResponse>();
        Assert.NotNull(customer);
        return customer.Id;
    }

    private static RaBillDraftRequest NewDraft(int projectId) => new()
    {
        ProjectId = projectId,
        BillNumber = $"RA-{Interlocked.Increment(ref _sequence)}",
        BillDate = new DateOnly(2026, 11, 14),
        PeriodStart = new DateOnly(2026, 11, 1),
        PeriodEnd = new DateOnly(2026, 11, 12),
        Notes = "Site measurement pending certification",
        Lines =
        [
            new() { Description = "RCC slab concrete", Unit = "m3",
                    Quantity = 10, Rate = 400 },
            new() { Description = "Steel reinforcement", Unit = "kg",
                    Quantity = 100, Rate = 75 }
        ]
    };

    private static async Task<int> CreateProject(HttpClient client, int? customerId = null)
    {
        var sequence = Interlocked.Increment(ref _sequence);
        var response = await client.PostAsJsonAsync("/api/projects",
            new ProjectRequest
            {
                Code = $"RA-PRJ-{sequence}", Name = $"Residential Building {sequence}",
                CustomerId = customerId ?? await CreateCustomer(client),
                Location = "Kanpur", ManagerName = "Site Manager",
                ContractValue = 5000000, ProgressPercentage = 0
            });
        response.EnsureSuccessStatusCode();
        var project = await response.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);
        return project.Id;
    }
}
