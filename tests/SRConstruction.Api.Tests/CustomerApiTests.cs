using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class CustomerApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _counter;
    private readonly ConstructionApiFactory _factory;

    public CustomerApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task CreateAndSearchCustomerWithoutInventedReceivable()
    {
        using var client = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        var request = NewCustomer();
        var response = await client.PostAsJsonAsync("/api/customers", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var customer = await response.Content.ReadFromJsonAsync<CustomerResponse>();
        Assert.NotNull(customer);
        Assert.True(customer.Id > 0);
        Assert.Null(customer.ReceivableBalance);
        Assert.Equal(request.Name, customer.Name);

        var details = await client.GetFromJsonAsync<CustomerResponse>(
            $"/api/customers/{customer.Id}");
        Assert.NotNull(details);
        Assert.Equal(customer.Id, details.Id);

        var result = await client.GetFromJsonAsync<PagedResult<CustomerResponse>>(
            $"/api/customers?search={request.Code}&page=1&pageSize=20");
        Assert.NotNull(result);
        Assert.Contains(result.Items, x => x.Id == customer.Id);
        var byContact = await client.GetFromJsonAsync<PagedResult<CustomerResponse>>(
            "/api/customers?search=Billing%20Contact");
        Assert.NotNull(byContact);
        Assert.Contains(byContact.Items, x => x.Id == customer.Id);
    }

    [Fact]
    public async Task DuplicateCodeAndInvalidNamesAreRejected()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var request = NewCustomer();

        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/customers", request)).StatusCode);
        request.Code = request.Code.ToLowerInvariant();
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/customers", request)).StatusCode);

        request.Code = "NEW-" + request.Code;
        request.Name = "  ";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/customers", request)).StatusCode);
    }

    [Fact]
    public async Task CustomerCanBeUpdatedDeactivatedAndFiltered()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var request = NewCustomer();
        var created = await client.PostAsJsonAsync("/api/customers", request);
        var customer = await created.Content.ReadFromJsonAsync<CustomerResponse>();
        Assert.NotNull(customer);

        request.ContactName = "New Site Contact";
        request.City = "Lucknow";
        Assert.Equal(HttpStatusCode.OK,
            (await client.PutAsJsonAsync(
                $"/api/customers/{customer.Id}", request)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PatchAsJsonAsync(
                $"/api/customers/{customer.Id}/status",
                new StatusRequest { IsActive = false })).StatusCode);

        var filtered = await client.GetFromJsonAsync<PagedResult<CustomerResponse>>(
            $"/api/customers?active=false&search={request.Code}");
        Assert.NotNull(filtered);
        var item = Assert.Single(filtered.Items);
        Assert.Equal("Lucknow", item.City);
        Assert.Equal("New Site Contact", item.ContactName);
        Assert.False(item.IsActive);
        Assert.Null(item.ReceivableBalance);
    }

    [Fact]
    public async Task ViewerAndStoreKeeperCannotChangeCustomer()
    {
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        using var keeper = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        var request = NewCustomer();

        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync("/api/customers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/customers", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await keeper.PostAsJsonAsync("/api/customers", request)).StatusCode);
        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/customers")).StatusCode);
    }

    [Fact]
    public async Task MobileNumbersAreValidatedNormalizedAndUniqueAcrossBothMasters()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var request = NewCustomer();
        request.Phone = "1234567890";
        var invalid = await client.PostAsJsonAsync("/api/customers", request);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("\"Phone\"", await invalid.Content.ReadAsStringAsync());

        request.Phone = "+91 98765-43210";
        var created = await client.PostAsJsonAsync("/api/customers", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var customer = await created.Content.ReadFromJsonAsync<CustomerResponse>();
        Assert.NotNull(customer);
        Assert.Equal("9876543210", customer.Phone);
        var byPhone = await client.GetFromJsonAsync<PagedResult<CustomerResponse>>(
            "/api/customers?search=9876543210");
        Assert.NotNull(byPhone);
        Assert.Equal(customer.Id, Assert.Single(byPhone.Items).Id);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(
            $"/api/customers/{customer.Id}", request)).StatusCode);

        var second = NewCustomer();
        second.Phone = customer.Phone;
        var duplicate = await client.PostAsJsonAsync("/api/customers", second);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("\"Phone\"", await duplicate.Content.ReadAsStringAsync());

        var supplier = new SupplierRequest { Code = "MOBILE-SUP", Name = "Supplier" };
        var supplierCreated = await client.PostAsJsonAsync("/api/suppliers", supplier);
        Assert.Equal(HttpStatusCode.Created, supplierCreated.StatusCode);
        var savedSupplier = await supplierCreated.Content.ReadFromJsonAsync<SupplierResponse>();
        Assert.NotNull(savedSupplier);
        supplier.Phone = customer.Phone;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(
            $"/api/suppliers/{savedSupplier.Id}", supplier)).StatusCode);
    }

    private static CustomerRequest NewCustomer() => new()
    {
        Code = $"CUS-{Interlocked.Increment(ref _counter):D6}",
        Name = $"Construction Client {_counter}",
        ContactName = "Billing Contact",
        City = "Kanpur"
    };
}
