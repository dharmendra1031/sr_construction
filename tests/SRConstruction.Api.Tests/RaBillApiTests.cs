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
    public async Task InactiveOrMissingProjectsCannotBeBilled()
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
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/ra-bills", request)).StatusCode);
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

    private static async Task<int> CreateProject(HttpClient client)
    {
        var sequence = Interlocked.Increment(ref _sequence);
        var response = await client.PostAsJsonAsync("/api/projects",
            new ProjectRequest
            {
                Code = $"RA-PRJ-{sequence}", Name = "Residential Building",
                ClientName = "Construction Owner",
                Location = "Kanpur", ManagerName = "Site Manager",
                ContractValue = 5000000, ProgressPercentage = 0
            });
        response.EnsureSuccessStatusCode();
        var project = await response.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);
        return project.Id;
    }
}
