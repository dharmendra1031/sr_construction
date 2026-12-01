using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class ProjectClientLinkApiTests : IClassFixture<ConstructionApiFactory>
{
    private readonly HttpClient client;
    public ProjectClientLinkApiTests(ConstructionApiFactory factory)
    {
        factory.Initialize();
        client = factory.CreateAuthenticatedClient();
    }

    [Fact]
    public async Task LegacyClientReviewRequiresAdministratorAndIsEmptyOnUpgradedSchema()
    {
        using var factory = new ConstructionApiFactory();
        factory.Initialize();
        using var accountant = factory.CreateAuthenticatedClient("Accountant");
        using var admin = factory.CreateAuthenticatedClient();
        const string route = "/api/projects/legacy-clients";
        Assert.Equal(HttpStatusCode.Forbidden, (await accountant.GetAsync(route)).StatusCode);
        var response = await admin.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"upgradePending\":false,\"projects\":[]}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task LinkedClientIsReusedAndWrongBillingClientIsRejected()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];
        async Task<CustomerResponse> AddClient(string code)
        {
            var response = await client.PostAsJsonAsync("/api/customers", new CustomerRequest { Code = code, Name = code });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<CustomerResponse>())!;
        }
        var customer = await AddClient("C-" + suffix);
        var other = await AddClient("O-" + suffix);
        var request = new ProjectRequest { Code = "P-" + suffix, Name = "Linked project", CustomerId = customer.Id,
            Location = "Kanpur", ManagerName = "Manager" };
        request.CustomerId = 0;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/projects", request)).StatusCode);
        request.CustomerId = customer.Id;
        var response = await client.PostAsJsonAsync("/api/projects", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var project = (await response.Content.ReadFromJsonAsync<ProjectResponse>())!;
        Assert.Equal(customer.Id, project.CustomerId);
        Assert.Equal(customer.Name, project.ClientName);
        var date = new DateOnly(2026, 12, 1);
        var draftResponse = await client.PostAsJsonAsync("/api/ra-bills", new RaBillDraftRequest {
            ProjectId = project.Id, BillNumber = "RA-1", BillDate = date, PeriodStart = date, PeriodEnd = date,
            Lines = [new RaBillLineRequest { Description = "Work", Unit = "sqm", Quantity = 1, Rate = 100 }] });
        Assert.Equal(HttpStatusCode.Created, draftResponse.StatusCode);
        var bill = (await draftResponse.Content.ReadFromJsonAsync<RaBillResponse>())!;
        Assert.Equal(customer.Id, bill.ProjectCustomerId);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/ra-bills/{bill.Id}/issue",
            new RaBillIssueRequest { CustomerId = other.Id, MeasurementVerified = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"/api/ra-bills/{bill.Id}/issue",
            new RaBillIssueRequest { MeasurementVerified = true })).StatusCode);
        request.CustomerId = other.Id;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/projects/{project.Id}", request)).StatusCode);
    }
}
