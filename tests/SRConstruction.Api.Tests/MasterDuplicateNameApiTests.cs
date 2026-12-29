using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class MasterDuplicateNameApiTests
{
    [Fact]
    public async Task DuplicateNamesAreRejectedWithinCorrectBusinessScope()
    {
        using var factory = new ConstructionApiFactory();
        using var client = factory.CreateAuthenticatedClient();
        async Task<T> Create<T>(string path, object request)
        {
            var response = await client.PostAsJsonAsync(path, request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<T>())!;
        }
        async Task Conflict(string path, object request) =>
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, request)).StatusCode);

        const string customers = "/api/customers";
        var customer = await Create<CustomerResponse>(customers, new { name = "Owner", city = "Kanpur" });
        await Conflict(customers, new { name = " owner ", city = " kanpur " });
        var another = await Create<CustomerResponse>(customers, new { name = "Owner", city = "Unnao" });
        await Create<CustomerResponse>(customers, new { name = "Owner", city = "Kanpur", phone = "9876543210" });
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{customers}/{another.Id}",
            new { name = " OWNER ", city = "Kanpur" })).StatusCode);

        const string projects = "/api/projects";
        var project = await Create<ProjectResponse>(projects, new { name = "Housing", customerId = customer.Id });
        await Conflict(projects, new { name = " housing ", customerId = customer.Id });
        var otherProject = await Create<ProjectResponse>(projects, new { name = "Housing", customerId = another.Id });
        const string sites = "/api/sites";
        var site = await Create<SiteResponse>(sites, new { name = "Unnao", projectId = project.Id });
        await Conflict(sites, new { name = " unnao ", projectId = project.Id });
        await Create<SiteResponse>(sites, new { name = "Unnao", projectId = otherProject.Id });
        var secondSite = await Create<SiteResponse>(sites, new { name = "Block B", projectId = project.Id });
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{sites}/{secondSite.Id}",
            new { name = "UNNAO", projectId = project.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"{sites}/{site.Id}",
            new { name = "Unnao", projectId = project.Id, location = "New address" })).StatusCode);

        const string materials = "/api/materials";
        await Create<MaterialResponse>(materials, new { name = "Cement", category = "Civil", unit = "Bag" });
        await Conflict(materials, new { name = " cement ", category = " CIVIL ", unit = "bag" });
        await Create<MaterialResponse>(materials, new { name = "Cement", category = "Civil", unit = "Kg" });
        await Create<MaterialResponse>(materials, new { name = "Cement", category = "Finishing", unit = "Bag" });

        const string suppliers = "/api/suppliers";
        await Create<SupplierResponse>(suppliers, new { name = "Vendor", city = "Kanpur" });
        await Conflict(suppliers, new { name = " vendor ", city = "KANPUR" });
        await Create<SupplierResponse>(suppliers, new { name = "Vendor", city = "Unnao" });

        const string warehouses = "/api/warehouses";
        await Create<WarehouseResponse>(warehouses, new { name = "Central Store" });
        await Conflict(warehouses, new { name = " central store " });

        const string accounts = "/api/money-accounts";
        var account = MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 0);
        account.Name = "Office";
        await Create<MoneyAccountResponse>(accounts, account);
        account.Code = ""; account.Name = " office ";
        await Conflict(accounts, account);
        var bank = MoneyAccountApiTests.NewAccount(MoneyAccountType.Bank, 0);
        bank.Name = "Office";
        await Create<MoneyAccountResponse>(accounts, bank);
    }
}
