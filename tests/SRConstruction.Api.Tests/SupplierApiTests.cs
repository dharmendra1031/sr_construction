using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class SupplierApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _counter;
    private readonly ConstructionApiFactory _factory;

    public SupplierApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task Supplier_Create_ReturnsNumericIdWithoutInventedBalance()
    {
        using var client = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        var response = await client.PostAsJsonAsync("/api/suppliers", NewSupplier());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var supplier = await response.Content.ReadFromJsonAsync<SupplierResponse>();
        Assert.NotNull(supplier);
        Assert.True(supplier.Id > 0);
        Assert.Null(supplier.OutstandingBalance);

        var details = await client.GetFromJsonAsync<SupplierResponse>(
            $"/api/suppliers/{supplier.Id}");
        Assert.NotNull(details);
        Assert.Equal(supplier.Code, details.Code);
    }

    [Fact]
    public async Task Supplier_DuplicateCode_IsRejectedCaseInsensitively()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var supplier = NewSupplier();

        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/suppliers", supplier)).StatusCode);

        supplier.Code = supplier.Code.ToLowerInvariant();
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/suppliers", supplier)).StatusCode);
    }

    [Fact]
    public async Task Supplier_ListSupportsNameSearch()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var supplier = NewSupplier();
        await client.PostAsJsonAsync("/api/suppliers", supplier);

        var result = await client.GetFromJsonAsync<PagedResult<SupplierResponse>>(
            "/api/suppliers?search=Steel%20Trader&page=1&pageSize=20");

        Assert.NotNull(result);
        Assert.Contains(result.Items, x => x.Code == supplier.Code);
        var byContact = await client.GetFromJsonAsync<PagedResult<SupplierResponse>>(
            "/api/suppliers?search=Purchase%20Manager");
        Assert.NotNull(byContact);
        Assert.Contains(byContact.Items, x => x.Code == supplier.Code);
    }

    [Fact]
    public async Task Supplier_InvalidName_ReturnsBadRequest()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var supplier = NewSupplier();
        supplier.Name = "   ";

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/suppliers", supplier)).StatusCode);
    }

    [Fact]
    public async Task Supplier_ViewerCannotWrite_ButCanRead()
    {
        using var client = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.OK,
            (await client.GetAsync("/api/suppliers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync("/api/suppliers", NewSupplier())).StatusCode);
    }

    [Fact]
    public async Task Supplier_StoreKeeperCannotChangeFinancialMaster()
    {
        using var client = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync("/api/suppliers", NewSupplier())).StatusCode);
    }

    [Fact]
    public async Task Supplier_UpdateAndDeactivate()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var supplier = NewSupplier();
        var created = await client.PostAsJsonAsync("/api/suppliers", supplier);
        var original = await created.Content.ReadFromJsonAsync<SupplierResponse>();
        Assert.NotNull(original);

        supplier.ContactName = "Updated Contact";
        var updated = await client.PutAsJsonAsync(
            $"/api/suppliers/{original.Id}", supplier);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var deactivated = await client.PatchAsJsonAsync(
            $"/api/suppliers/{original.Id}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.NoContent, deactivated.StatusCode);

        var details = await client.GetFromJsonAsync<SupplierResponse>(
            $"/api/suppliers/{original.Id}");
        Assert.NotNull(details);
        Assert.Equal("Updated Contact", details.ContactName);
        Assert.False(details.IsActive);
    }

    private static SupplierRequest NewSupplier() => new()
    {
        Code = $"SUP-{Interlocked.Increment(ref _counter):D6}",
        Name = $"Steel Trader {_counter}",
        ContactName = "Purchase Manager",
        City = "Kanpur"
    };
}
