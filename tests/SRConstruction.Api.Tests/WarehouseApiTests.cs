using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class WarehouseApiTests : IClassFixture<ConstructionApiFactory>
{
    private readonly ConstructionApiFactory _factory;
    public WarehouseApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task WarehouseLifecycleAndTypedLookup()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var code = "WH-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        var request = new WarehouseRequest { Code = code.ToLowerInvariant(), Name = "Main Godown", Location = "Kanpur" };
        var result = await admin.PostAsJsonAsync("/api/warehouses", request);
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        var item = (await result.Content.ReadFromJsonAsync<WarehouseResponse>())!;
        Assert.Equal(code, item.Code);
        Assert.True(item.IsActive);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/warehouses", request)).StatusCode);
        var projectResponse = await admin.PostAsJsonAsync("/api/projects", new ProjectRequest
        {
            Code = code, Name = "Project A", CustomerId = await ProjectClientTestData.CreateAsync(admin, "Owner"), Location = "Kanpur",
            ManagerName = "Manager", ContractValue = 100000
        });
        projectResponse.EnsureSuccessStatusCode();
        var project = (await projectResponse.Content.ReadFromJsonAsync<ProjectResponse>())!;
        var siteResponse = await admin.PostAsJsonAsync("/api/sites", new SiteRequest
        {
            ProjectId = project.Id, Code = code, Name = "Site A", Location = "Kanpur",
            SupervisorName = "Supervisor", WorkStage = "Foundation"
        });
        siteResponse.EnsureSuccessStatusCode();
        var site = (await siteResponse.Content.ReadFromJsonAsync<SiteResponse>())!;
        var locations = (await admin.GetFromJsonAsync<PagedResult<StockLocationResponse>>($"/api/stock/locations?search={code}&active=true"))!;
        Assert.Equal(2, locations.Total);
        Assert.Contains(locations.Items, x => x.LocationType == "Warehouse" && x.Id == item.Id && x.ProjectId == null);
        Assert.Contains(locations.Items, x => x.LocationType == "Site" && x.Id == site.Id && x.ProjectId == project.Id);
        var secondPage = (await admin.GetFromJsonAsync<PagedResult<StockLocationResponse>>($"/api/stock/locations?search={code}&page=2&pageSize=1"))!;
        Assert.Equal(2, secondPage.Total);
        Assert.Single(secondPage.Items);
        request.Name = "Central Godown";
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/warehouses/{item.Id}", request)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PatchAsJsonAsync($"/api/warehouses/{item.Id}/status", new StatusRequest { IsActive = false })).StatusCode);
        locations = (await admin.GetFromJsonAsync<PagedResult<StockLocationResponse>>($"/api/stock/locations?search={code}&active=true"))!;
        Assert.Equal("Site", Assert.Single(locations.Items).LocationType);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/warehouses", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PatchAsJsonAsync($"/api/warehouses/{item.Id}/status", new StatusRequest { IsActive = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/api/stock/locations")).StatusCode);
        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/stock/locations")).StatusCode);
    }
}
