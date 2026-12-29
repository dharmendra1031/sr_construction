using System.Net.Http.Json;
using SRConstruction.Api.Contracts;

namespace SRConstruction.Api.Tests;

internal static class ProjectClientTestData
{
    public static async Task<int> CreateAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/customers", new CustomerRequest
        {
            Code = "PRC-" + Guid.NewGuid().ToString("N")[..20],
            Name = name + " " + Guid.NewGuid().ToString("N")[..8]
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CustomerResponse>())!.Id;
    }
}
