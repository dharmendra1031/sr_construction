using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class MaterialCatalogApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly ConstructionApiFactory _factory;
    private readonly HttpClient _client;

    public MaterialCatalogApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedClient();
    }

    private static string Code(string type) =>
        type + "-" + Interlocked.Increment(ref _sequence).ToString("D6");

    private async Task<MaterialClassificationResponse> Classification(
        string level, int? parent, string name)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/material-catalog/classifications",
            new MaterialClassificationRequest
            {
                Code = Code("CLS"), Name = name,
                Level = level, ParentId = parent
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var row = await response.Content.ReadFromJsonAsync<MaterialClassificationResponse>();
        Assert.NotNull(row);
        Assert.True(row.Id > 0);
        return row;
    }

    [Fact]
    public async Task Masters_CreateHierarchyAndUnit_AndAssignToMaterial()
    {
        var group = await Classification("Group", null, Code("Civil"));
        var subgroup = await Classification("Subgroup", group.Id, Code("Bind"));
        var category = await Classification("Category", subgroup.Id, Code("Cement"));
        var unitCode = Code("BAG");
        var unitResponse = await _client.PostAsJsonAsync("/api/material-catalog/units",
            new MaterialUnitRequest
            {
                Code = unitCode, Name = Code("Bag"), Symbol = "bag", UnitType = "Count"
            });
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var unit = await unitResponse.Content.ReadFromJsonAsync<MaterialUnitResponse>();
        Assert.NotNull(unit);
        Assert.True(unit.Id > 0);

        var wrongParent = await _client.PostAsJsonAsync(
            "/api/material-catalog/classifications",
            new MaterialClassificationRequest
            {
                Code = Code("BAD"), Name = Code("Wrong"), Level = "Category",
                ParentId = group.Id
            });
        Assert.Equal(HttpStatusCode.BadRequest, wrongParent.StatusCode);

        var duplicateCode = await _client.PostAsJsonAsync("/api/material-catalog/units",
            new MaterialUnitRequest
            {
                Code = unitCode, Name = Code("Different"), Symbol = "bag", UnitType = "Count"
            });
        Assert.Equal(HttpStatusCode.BadRequest, duplicateCode.StatusCode);

        var materialRequest = new MaterialRequest
        {
            Code = Code("MAT"), Name = Code("Managed construction cement"),
            Category = category.Name, Unit = unit.Code,
            ClassificationId = category.Id, UnitId = unit.Id,
            StandardRate = 350, ReorderLevel = 5
        };
        var materialResponse = await _client.PostAsJsonAsync("/api/materials", materialRequest);
        Assert.Equal(HttpStatusCode.Created, materialResponse.StatusCode);
        var material = await materialResponse.Content.ReadFromJsonAsync<MaterialResponse>();
        Assert.NotNull(material);
        Assert.Equal(category.Id, material.ClassificationId);
        Assert.Equal(unit.Id, material.UnitId);
        Assert.Equal(category.Name, material.Category);
        Assert.Equal(unitCode, material.Unit);
        Assert.True(material.Id > 0);

        var mismatch = await _client.PostAsJsonAsync("/api/materials",
            new MaterialRequest
            {
                Code = Code("MAT"), Name = "Invalid category code pairing",
                Category = "Wrong", Unit = unit.Code,
                ClassificationId = category.Id, UnitId = unit.Id,
                StandardRate = 1, ReorderLevel = 0
            });
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);

        var blockedCategory = await _client.PatchAsJsonAsync(
            $"/api/material-catalog/classifications/{category.Id}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict, blockedCategory.StatusCode);
        var blockedUnit = await _client.PatchAsJsonAsync(
            $"/api/material-catalog/units/{unit.Id}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict, blockedUnit.StatusCode);

        var rows = await _client.GetFromJsonAsync<PagedResult<MaterialClassificationResponse>>(
            "/api/material-catalog/classifications?level=Category&active=true");
        Assert.NotNull(rows);
        Assert.Contains(rows.Items, x => x.Id == category.Id);
    }

    [Fact]
    public async Task ManagedMaterial_CannotLoseMappingsOrReactivateWithInactiveMasters()
    {
        var group = await Classification("Group", null, Code("Civil"));
        var subgroup = await Classification("Subgroup", group.Id, Code("Bind"));
        var category = await Classification("Category", subgroup.Id, Code("Cement"));
        var unitResponse = await _client.PostAsJsonAsync("/api/material-catalog/units",
            new MaterialUnitRequest
            {
                Code = Code("BAG"), Name = Code("Bag"), Symbol = "bag", UnitType = "Count"
            });
        Assert.Equal(HttpStatusCode.Created, unitResponse.StatusCode);
        var unit = (await unitResponse.Content.ReadFromJsonAsync<MaterialUnitResponse>())!;
        var request = new MaterialRequest
        {
            Code = Code("MAT"), Name = Code("Mapped cement"), Category = category.Name,
            Unit = unit.Code, ClassificationId = category.Id, UnitId = unit.Id,
            StandardRate = 350, ReorderLevel = 5
        };
        var created = await _client.PostAsJsonAsync("/api/materials", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var material = (await created.Content.ReadFromJsonAsync<MaterialResponse>())!;
        request.ClassificationId = null;
        request.UnitId = null;
        Assert.Equal(HttpStatusCode.Conflict,
            (await _client.PutAsJsonAsync($"/api/materials/{material.Id}", request)).StatusCode);
        var persisted = (await _client.GetFromJsonAsync<MaterialResponse>($"/api/materials/{material.Id}"))!;
        Assert.Equal(category.Id, persisted.ClassificationId);
        Assert.Equal(unit.Id, persisted.UnitId);

        async Task<HttpStatusCode> Status(string path, bool active) =>
            (await _client.PatchAsJsonAsync(path + "/status", new StatusRequest { IsActive = active })).StatusCode;

        var materialPath = $"/api/materials/{material.Id}";
        var unitPath = $"/api/material-catalog/units/{unit.Id}";
        var categoryPath = $"/api/material-catalog/classifications/{category.Id}";
        var subgroupPath = $"/api/material-catalog/classifications/{subgroup.Id}";
        var groupPath = $"/api/material-catalog/classifications/{group.Id}";

        Assert.Equal(HttpStatusCode.NoContent, await Status(materialPath, false));
        Assert.Equal(HttpStatusCode.NoContent, await Status(unitPath, false));
        Assert.Equal(HttpStatusCode.Conflict, await Status(materialPath, true));
        Assert.Equal(HttpStatusCode.NoContent, await Status(unitPath, true));
        Assert.Equal(HttpStatusCode.NoContent, await Status(categoryPath, false));
        Assert.Equal(HttpStatusCode.NoContent, await Status(subgroupPath, false));
        Assert.Equal(HttpStatusCode.NoContent, await Status(groupPath, false));
        Assert.Equal(HttpStatusCode.Conflict, await Status(materialPath, true));
        Assert.False((await _client.GetFromJsonAsync<MaterialResponse>(materialPath))!.IsActive);
        Assert.Equal(HttpStatusCode.NoContent, await Status(groupPath, true));
        Assert.Equal(HttpStatusCode.NoContent, await Status(subgroupPath, true));
        Assert.Equal(HttpStatusCode.NoContent, await Status(categoryPath, true));
        Assert.Equal(HttpStatusCode.NoContent, await Status(materialPath, true));
        Assert.True((await _client.GetFromJsonAsync<MaterialResponse>(materialPath))!.IsActive);
    }

    [Fact]
    public async Task StoreKeeper_CanReadMasters_ButCannotAlterCatalog()
    {
        using var keeper = _factory.CreateAuthenticatedClient("StoreKeeper");
        var list = await keeper.GetAsync("/api/material-catalog/units");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);

        var create = await keeper.PostAsJsonAsync("/api/material-catalog/units",
            new MaterialUnitRequest
            {
                Code = Code("SEC"), Name = Code("Restricted"),
                Symbol = "x", UnitType = "Count"
            });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }
}
