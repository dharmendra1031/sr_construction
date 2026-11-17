using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class InvoiceTaxPostingApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly ConstructionApiFactory _factory;

    public InvoiceTaxPostingApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        _factory.Initialize();
    }

    [Fact]
    public void GstCalculatorSplitsAndRoundsEveryLine()
    {
        var local = InvoiceTaxCalculator.CalculateLine(12, "995411", 1.05m,
            5m, "IntraState");
        Assert.Equal(0.03m, local.Cgst);
        Assert.Equal(0.03m, local.Sgst);
        Assert.Equal(0m, local.Igst);
        Assert.Equal(1.11m, local.Total);

        var interstate = InvoiceTaxCalculator.CalculateLine(12, "995411",
            1.05m, 5m, "InterState");
        Assert.Equal(0.05m, interstate.Igst);
        Assert.Equal(1.10m, interstate.Total);
        Assert.Equal(20m, InvoiceTaxCalculator.EstimatedWithholding(1000, 2m));
    }

    [Fact]
    public async Task ReceivedPurchasePostsOneImmutableTaxSnapshotWithCorrectGstSplit()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var (supplier, site, material) = await CreatePurchaseMasters(admin);
        var draft = await Create<PurchaseInvoiceResponse>(
            admin, "/api/purchase-invoices", new PurchaseInvoiceDraftRequest
            {
                SupplierId = supplier, SiteId = site,
                InvoiceDate = new DateOnly(2026, 11, 14),
                InvoiceNumber = Reference("TAX-PUR"),
                Lines = [new()
                {
                    MaterialId = material, Quantity = 2, UnitPrice = 100.05m
                }]
            });

        var request = NewRequest("Purchase", draft.Id,
            draft.Lines.Select(x => x.Id).ToArray(), "IntraState", 18);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/invoice-tax-postings/preview", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsync($"/api/purchase-invoices/{draft.Id}/receive", null))
                .StatusCode);

        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        using var guest = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/invoice-tax-postings/preview", request))
                .StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsJsonAsync("/api/invoice-tax-postings", request))
                .StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await guest.GetAsync("/api/invoice-tax-postings")).StatusCode);

        var preview = await accountant.PostAsJsonAsync(
            "/api/invoice-tax-postings/preview", request);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var calc = (await preview.Content.ReadFromJsonAsync<InvoiceTaxPostingResponse>())!;
        Assert.Null(calc.Id);
        Assert.Equal(200.10m, calc.TaxableAmount);
        Assert.Equal(18.01m, calc.Cgst);
        Assert.Equal(18.01m, calc.Sgst);
        Assert.Equal(36.02m, calc.GstTotal);
        Assert.Equal(236.12m, calc.InvoiceTotal);
        Assert.Equal(0m, calc.EstimatedTds);

        request.ComplianceConfirmed = false;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/invoice-tax-postings", request))
                .StatusCode);
        request.ComplianceConfirmed = true;
        request.SellerStateCode = "27";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/invoice-tax-postings", request))
                .StatusCode);
        request.SellerStateCode = "09";
        request.Lines[0].HsnSac = "INVALID";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/invoice-tax-postings", request))
                .StatusCode);
        request.Lines[0].HsnSac = "252329";
        request.Lines[0].SourceLineId = int.MaxValue;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/invoice-tax-postings", request))
                .StatusCode);
        request.Lines[0].SourceLineId = draft.Lines[0].Id;

        var savedResponse = await admin.PostAsJsonAsync("/api/invoice-tax-postings", request);
        Assert.Equal(HttpStatusCode.Created, savedResponse.StatusCode);
        var saved = (await savedResponse.Content.ReadFromJsonAsync<InvoiceTaxPostingResponse>())!;
        Assert.True(saved.Id > 0);
        Assert.Equal(calc.GstTotal, saved.GstTotal);
        Assert.Equal(calc.InvoiceTotal, saved.InvoiceTotal);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/invoice-tax-postings", request))
                .StatusCode);

        var fromDocument = await viewer.GetFromJsonAsync<InvoiceTaxPostingResponse>(
            $"/api/invoice-tax-postings/document/Purchase/{draft.Id}");
        Assert.Equal(saved.Id, fromDocument!.Id);
        Assert.Equal("252329", Assert.Single(fromDocument.Lines).HsnSac);
        var purchase = await admin.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{draft.Id}");
        Assert.Equal(200.10m, purchase!.Outstanding); // Existing pre-tax payable unchanged.
        var totals = await viewer.GetFromJsonAsync<TaxRegisterTotalsResponse>(
            "/api/invoice-tax-postings/summary?documentType=Purchase");
        Assert.True(totals!.GstTotal >= 36.02m);
        Assert.True(totals.PurchaseGst >= 36.02m);
        Assert.Equal(0m, totals.OutputGst);
    }

    [Fact]
    public async Task IssuedRaBillPostsInterStateGstAndTdsEstimateWithoutDeduction()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var project = await Create<ProjectResponse>(admin, "/api/projects",
            new ProjectRequest
            {
                Code = Reference("TAX-PRJ"), Name = "Tax Test Project",
                ClientName = "Project Client", Location = "Kanpur",
                ManagerName = "Site Engineer", ContractValue = 100000
            });
        var customer = await Create<CustomerResponse>(admin, "/api/customers",
            new CustomerRequest
            {
                Code = Reference("TAX-CUST"), Name = "RA Tax Customer",
                ContactName = "Accounts", Phone = "9000000000", City = "Kanpur"
            });
        var draft = await Create<RaBillResponse>(admin, "/api/ra-bills",
            new RaBillDraftRequest
            {
                ProjectId = project.Id,
                BillNumber = Reference("TAX-RA"),
                BillDate = new DateOnly(2026, 11, 14),
                PeriodStart = new DateOnly(2026, 11, 1),
                PeriodEnd = new DateOnly(2026, 11, 12),
                Lines = [new() { Description = "RCC work", Unit = "m3",
                    Quantity = 2, Rate = 500 }]
            });
        Assert.Equal(HttpStatusCode.Created,
            (await admin.PostAsJsonAsync($"/api/ra-bills/{draft.Id}/issue",
                new RaBillIssueRequest { CustomerId = customer.Id,
                    MeasurementVerified = true })).StatusCode);

        var request = NewRequest("RaBill", draft.Id,
            draft.Lines.Select(x => x.Id).ToArray(), "InterState", 18);
        request.PlaceOfSupplyStateCode = "27";
        request.BuyerGstin = "27ABCDE1234F1Z5";
        request.TdsRate = 2m;
        request.TdsSection = "393(1) Table 6(i)";

        var result = await admin.PostAsJsonAsync("/api/invoice-tax-postings", request);
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        var tax = (await result.Content.ReadFromJsonAsync<InvoiceTaxPostingResponse>())!;
        Assert.Equal(1000m, tax.TaxableAmount);
        Assert.Equal(0m, tax.Cgst);
        Assert.Equal(0m, tax.Sgst);
        Assert.Equal(180m, tax.Igst);
        Assert.Equal(1180m, tax.InvoiceTotal);
        Assert.Equal(20m, tax.EstimatedTds);
        Assert.NotNull(tax.PostedUtc);

        var ra = await admin.GetFromJsonAsync<RaBillResponse>(
            $"/api/ra-bills/{draft.Id}");
        Assert.Equal(1000m, ra!.OpenAmount); // TDS is not yet an actual withholding.
        var report = await admin.GetFromJsonAsync<PagedResult<TaxRegisterRowResponse>>(
            "/api/invoice-tax-postings?documentType=RaBill&fromDate=2026-11-01&toDate=2026-11-30");
        Assert.Contains(report!.Items, row => row.Id == tax.Id &&
            row.GstTotal == 180m && row.EstimatedTds == 20m);
        var totals = await admin.GetFromJsonAsync<TaxRegisterTotalsResponse>(
            "/api/invoice-tax-postings/summary?documentType=RaBill&fromDate=2026-11-01&toDate=2026-11-30");
        Assert.True(totals!.Igst >= 180m && totals.EstimatedTds >= 20m);
        Assert.True(totals.OutputGst >= 180m);
        Assert.Equal(0m, totals.PurchaseGst);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.GetAsync("/api/invoice-tax-postings?fromDate=2026-12-01&toDate=2026-11-01"))
                .StatusCode);
    }

    private static InvoiceTaxPostingRequest NewRequest(
        string type, int id, int[] lineIds, string mode, decimal gstRate) =>
        new()
        {
            DocumentType = type, DocumentId = id, TaxMode = mode,
            SellerStateCode = "09", PlaceOfSupplyStateCode = "09",
            SellerGstin = "09ABCDE1234F1Z5",
            TdsRate = 0, ComplianceConfirmed = true,
            Lines = lineIds.Select(lineId => new InvoiceTaxLineRequest
            {
                SourceLineId = lineId, HsnSac = "252329", GstRate = gstRate
            }).ToList()
        };

    private static async Task<(int SupplierId, int SiteId, int MaterialId)>
        CreatePurchaseMasters(HttpClient client)
    {
        var supplier = await Create<SupplierResponse>(client, "/api/suppliers",
            new SupplierRequest
            {
                Code = Reference("TAX-SUP"), Name = "Vendor",
                ContactName = "Sales", Phone = "9000000000", City = "Kanpur"
            });
        var project = await Create<ProjectResponse>(client, "/api/projects",
            new ProjectRequest
            {
                Code = Reference("TAX-PROJ"), Name = "Tax Procurement Site",
                ClientName = "Test Client", Location = "Kanpur",
                ManagerName = "Manager", ContractValue = 100000
            });
        var site = await Create<SiteResponse>(client, "/api/sites",
            new SiteRequest
            {
                ProjectId = project.Id, Code = Reference("TAX-SIT"),
                Name = "Purchase Site", Location = "Kanpur",
                SupervisorName = "Supervisor", WorkStage = "Foundation"
            });
        var material = await Create<MaterialResponse>(client, "/api/materials",
            new MaterialRequest
            {
                Code = Reference("TAX-MAT"), Name = "Taxable Material",
                Category = "Civil", Unit = "Bag",
                StandardRate = 100, ReorderLevel = 2
            });
        return (supplier.Id, site.Id, material.Id);
    }

    private static async Task<T> Create<T>(HttpClient client, string url, object request)
    {
        var result = await client.PostAsJsonAsync(url, request);
        result.EnsureSuccessStatusCode();
        var item = await result.Content.ReadFromJsonAsync<T>();
        Assert.NotNull(item);
        return item;
    }

    private static string Reference(string prefix) =>
        $"{prefix}-{Interlocked.Increment(ref _sequence):D6}";
}
