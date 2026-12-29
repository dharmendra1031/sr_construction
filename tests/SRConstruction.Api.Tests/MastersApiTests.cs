using SRConstruction.Api.Entities;
using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class MastersApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly HttpClient _client;
    private readonly ConstructionApiFactory _factory;

    public MastersApiTests(ConstructionApiFactory factory)
    {
        factory.Initialize();
        _factory = factory;
        _client = factory.CreateAuthenticatedClient();
    }

    [Fact]
    public async Task CreateProject_AssignsNumericId()
    {
        var response = await _client.PostAsJsonAsync("/api/projects", await NewProject());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var project = await response.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);
        Assert.True(project.Id > 0);

        var get = await _client.GetAsync($"/api/projects/{project.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }

    [Fact]
    public async Task ProjectContractValueMayBeBlankWithoutBlockingSiteCreation()
    {
        var request = await NewProject();
        request.ContractValue = null;
        request.ManagerName = null;
        request.ProgressPercentage = 0;
        var created = await _client.PostAsJsonAsync("/api/projects", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var project = (await created.Content.ReadFromJsonAsync<ProjectResponse>())!;
        Assert.Equal(0m, project.ContractValue);
        Assert.Equal("", project.ManagerName);
        Assert.Equal(0m, project.ProgressPercentage);
        Assert.Equal(HttpStatusCode.Created,
            (await _client.PostAsJsonAsync("/api/sites", NewSite(project.Id))).StatusCode);
        request.ContractValue = 1234.50m;
        var updated = await _client.PutAsJsonAsync($"/api/projects/{project.Id}", request);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(1234.50m, (await updated.Content.ReadFromJsonAsync<ProjectResponse>())!.ContractValue);
        request.ContractValue = -1;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PutAsJsonAsync($"/api/projects/{project.Id}", request)).StatusCode);
    }

    [Fact]
    public async Task MasterNumbers_AreGeneratedAndPreservedOnEdit()
    {
        var request = await NewProject();
        request.Code = "";
        request.Location = null;
        var firstResult = await _client.PostAsJsonAsync("/api/projects", request);
        Assert.Equal(HttpStatusCode.Created, firstResult.StatusCode);
        var first = (await firstResult.Content.ReadFromJsonAsync<ProjectResponse>())!;
        Assert.True(long.TryParse(first.Code, out var firstNumber));
        Assert.Equal("", first.Location);
        request.Name = "Another automatically numbered project";
        var secondResult = await _client.PostAsJsonAsync("/api/projects", request);
        Assert.Equal(HttpStatusCode.Created, secondResult.StatusCode);
        var second = (await secondResult.Content.ReadFromJsonAsync<ProjectResponse>())!;
        Assert.Equal(firstNumber + 1, long.Parse(second.Code));
        request.Name = "Updated automatic project";
        var updatedResult = await _client.PutAsJsonAsync($"/api/projects/{first.Id}", request);
        Assert.Equal(HttpStatusCode.OK, updatedResult.StatusCode);
        Assert.Equal(first.Code, (await updatedResult.Content.ReadFromJsonAsync<ProjectResponse>())!.Code);

        var site = NewSite(first.Id, "");
        site.Location = null;
        site.SupervisorName = null;
        site.WorkStage = null;
        var siteOneResult = await _client.PostAsJsonAsync("/api/sites", site);
        Assert.Equal(HttpStatusCode.Created, siteOneResult.StatusCode);
        var firstSite = (await siteOneResult.Content.ReadFromJsonAsync<SiteResponse>())!;
        Assert.Equal("1", firstSite.Code);
        Assert.Equal("", firstSite.Location);
        Assert.Equal("", firstSite.SupervisorName);
        Assert.Equal("", firstSite.WorkStage);
        site.Name = "Second site";
        var siteTwoResult = await _client.PostAsJsonAsync("/api/sites", site);
        Assert.Equal(HttpStatusCode.Created, siteTwoResult.StatusCode);
        Assert.Equal("2", (await siteTwoResult.Content.ReadFromJsonAsync<SiteResponse>())!.Code);
    }

    [Fact]
    public async Task CreateProject_DuplicateCode_ReturnsConflict()
    {
        var request = await NewProject();
        var first = await _client.PostAsJsonAsync("/api/projects", request);
        var second = await _client.PostAsJsonAsync("/api/projects", request);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task ProjectList_SearchMatchesProjectCode()
    {
        var request = await NewProject();
        await _client.PostAsJsonAsync("/api/projects", request);

        var result = await _client.GetFromJsonAsync<PagedResult<ProjectResponse>>(
            $"/api/projects?search={request.Code}");

        Assert.NotNull(result);
        Assert.Contains(result.Items, item => item.Code == request.Code);
    }

    [Fact]
    public async Task Site_RequiresExistingActiveProject()
    {
        var missing = NewSite(9999999);
        var invalid = await _client.PostAsJsonAsync("/api/sites", missing);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var project = await CreateProjectAsync();
        var status = await _client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/status", new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.NoContent, status.StatusCode);

        var inactive = await _client.PostAsJsonAsync("/api/sites", NewSite(project.Id));
        Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);
    }

    [Fact]
    public async Task SiteCode_IsUniqueInsideEachProject()
    {
        var project = await CreateProjectAsync();
        var otherProject = await CreateProjectAsync();
        var site = NewSite(project.Id);

        var first = await _client.PostAsJsonAsync("/api/sites", site);
        var duplicate = await _client.PostAsJsonAsync("/api/sites", site);
        var other = await _client.PostAsJsonAsync("/api/sites", NewSite(otherProject.Id, site.Code));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Created, other.StatusCode);
    }

    [Fact]
    public async Task CompletedProjectCanOnlyBeReopenedByAdmin()
    {
        var project = await CreateProjectAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/status", new StatusRequest { IsActive = false })).StatusCode);
        using var manager = _factory.CreateAuthenticatedClient(UserRoles.ProjectManager);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/status", new StatusRequest { IsActive = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/status", new StatusRequest { IsActive = true })).StatusCode);
        Assert.True((await _client.GetFromJsonAsync<ProjectResponse>($"/api/projects/{project.Id}"))!.IsActive);
    }

    [Fact]
    public async Task ProjectWithActiveSite_CannotBeDeactivated()
    {
        var project = await CreateProjectAsync();
        var site = await _client.PostAsJsonAsync("/api/sites", NewSite(project.Id));
        Assert.Equal(HttpStatusCode.Created, site.StatusCode);

        var response = await _client.PatchAsJsonAsync(
            $"/api/projects/{project.Id}/status", new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Material_RejectsNegativeStandardRate()
    {
        var invalid = NewMaterial();
        invalid.StandardRate = -5;

        var response = await _client.PostAsJsonAsync("/api/materials", invalid);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Material_DuplicateCodeIsRejected()
    {
        var material = NewMaterial();
        var created = await _client.PostAsJsonAsync("/api/materials", material);
        var duplicate = await _client.PostAsJsonAsync("/api/materials", material);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Material_UpdateAndStatusWork()
    {
        var request = NewMaterial();
        request.Name = null;
        var created = await _client.PostAsJsonAsync("/api/materials", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var material = await created.Content.ReadFromJsonAsync<MaterialResponse>();
        Assert.NotNull(material);
        Assert.Equal(material.Code, material.Name);

        var update = new MaterialRequest
        {
            Code = material.Code,
            Name = "OPC Cement 53 Grade",
            Category = "Cement",
            Unit = "Bag",
            StandardRate = 425,
            ReorderLevel = 500
        };

        var saved = await _client.PutAsJsonAsync($"/api/materials/{material.Id}", update);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var status = await _client.PatchAsJsonAsync(
            $"/api/materials/{material.Id}/status", new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.NoContent, status.StatusCode);

        var updated = await _client.GetFromJsonAsync<MaterialResponse>($"/api/materials/{material.Id}");
        Assert.NotNull(updated);
        Assert.False(updated.IsActive);
        Assert.Equal(425m, updated.StandardRate);
    }

    [Fact]
    public async Task Material_IdentityOnlyEditPreservesLegacySettings()
    {
        var legacy = NewMaterial();
        legacy.StandardRate = 125;
        legacy.ReorderLevel = 8;
        var created = await _client.PostAsJsonAsync("/api/materials", legacy);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var material = (await created.Content.ReadFromJsonAsync<MaterialResponse>())!;
        var saved = await _client.PutAsJsonAsync($"/api/materials/{material.Id}", new
        {
            name = "Updated material", category = material.Category, unit = material.Unit
        });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var updated = (await saved.Content.ReadFromJsonAsync<MaterialResponse>())!;
        Assert.Equal("Updated material", updated.Name);
        Assert.Equal(125m, updated.StandardRate);
        Assert.Equal(8m, updated.ReorderLevel);
        // New identity-only material needs neither setting.
        var fresh = await _client.PostAsJsonAsync("/api/materials", new
        {
            name = "New material", category = material.Category, unit = material.Unit
        });
        Assert.Equal(HttpStatusCode.Created, fresh.StatusCode);
        var clean = (await fresh.Content.ReadFromJsonAsync<MaterialResponse>())!;
        Assert.Equal(0m, clean.StandardRate);
        Assert.Equal(0m, clean.ReorderLevel);
    }

    private async Task<ProjectResponse> CreateProjectAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/projects", await NewProject());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProjectResponse>())!;
    }

    private async Task<ProjectRequest> NewProject() => new()
    {
        Code = NextCode("PRJ"),
        Name = "Tower Construction",
        CustomerId = await ProjectClientTestData.CreateAsync(_client, "Northline Projects"),
        Location = "Kanpur",
        ManagerName = "Project Manager",
        ContractValue = 35000000,
        ProgressPercentage = 10
    };

    private static SiteRequest NewSite(int projectId, string? code = null) => new()
    {
        ProjectId = projectId,
        Code = code ?? NextCode("SIT"),
        Name = "Tower 1 Site",
        Location = "Civil Lines, Kanpur",
        SupervisorName = "Site Supervisor",
        WorkStage = "Foundation"
    };

    private static MaterialRequest NewMaterial() => new()
    {
        Code = NextCode("MAT"),
        Name = $"TMT Steel 12 mm {_sequence}",
        Category = "Steel",
        Unit = "MT",
        StandardRate = 59000,
        ReorderLevel = 10
    };

    private static string NextCode(string prefix) =>
        $"{prefix}-{Interlocked.Increment(ref _sequence):D6}";
}
