using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using SRConstruction.Api.Contracts;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class RetiredBillingApiTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task NewBillingAndUnfundedSupplierPaymentsAreRejected(string environment)
    {
        using var fixture = new ConstructionApiFactory();
        fixture.Initialize();
        using var deployed = fixture.WithWebHostBuilder(builder => builder.UseEnvironment(environment));
        using var client = deployed.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        var signedIn = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Email = ConstructionApiFactory.AdminEmail, Password = ConstructionApiFactory.TestPassword
        });
        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        var login = (await signedIn.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", login.AccessToken);
        var date = new DateOnly(2026, 11, 14);
        var bill = new RaBillDraftRequest
        {
            ProjectId = 1, BillNumber = "RETIRED", BillDate = date, PeriodStart = date, PeriodEnd = date,
            Lines = [new() { Unit = "PCS", Quantity = 1, Rate = 10 }]
        };
        Assert.Equal(HttpStatusCode.Gone, (await client.PostAsJsonAsync("/api/ra-bills", bill)).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await client.PostAsJsonAsync("/api/ra-bills/1/issue",
            new RaBillIssueRequest { MeasurementVerified = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/ra-bills")).StatusCode);
        var payment = await client.PostAsJsonAsync("/api/purchase-payments", new PurchasePaymentRequest
        {
            PurchaseInvoiceId = 1, Amount = 10, PaymentDate = date, Method = "Cash", Reference = "NO-ACCOUNT"
        });
        Assert.Equal(HttpStatusCode.BadRequest, payment.StatusCode);
        Assert.Contains("Cash/Bank account", await payment.Content.ReadAsStringAsync());
        var voucher = await client.PostAsJsonAsync("/api/purchase-payments/vouchers", new PurchasePaymentVoucherRequest
        {
            PaymentDate = date, Method = "Cash", Reference = "NO-ACCOUNT-VOUCHER",
            Lines = [new() { PurchaseInvoiceId = 1, Amount = 10 }]
        });
        Assert.Equal(HttpStatusCode.BadRequest, voucher.StatusCode);
        Assert.Contains("Cash/Bank account", await voucher.Content.ReadAsStringAsync());
    }
}
