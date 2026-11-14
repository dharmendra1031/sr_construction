using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class PurchaseInvoiceApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly ConstructionApiFactory _factory;

    public PurchaseInvoiceApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task DraftRecordsLinesAndTotalsWithoutPostingStock()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materialIds) = await CreateMasters(client);

        var draft = NewInvoice(supplierId, siteId, materialIds);
        draft.Lines[0].Quantity = 12.500m;
        draft.Lines[0].UnitPrice = 410.25m;
        draft.Lines[1].Quantity = 2;
        draft.Lines[1].UnitPrice = 100;
        var response = await client.PostAsJsonAsync("/api/purchase-invoices", draft);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invoice = await response.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);
        Assert.True(invoice.Id > 0);
        Assert.Equal("Draft", invoice.Status);
        Assert.Equal(5328.13m, invoice.Amount);
        Assert.Equal(2, invoice.Lines.Count);
        Assert.All(invoice.Lines, x => Assert.True(x.Id > 0));

        var get = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{invoice.Id}");
        Assert.NotNull(get);
        Assert.Equal(invoice.Amount, get.Amount);

        var list = await client.GetFromJsonAsync<PagedResult<PurchaseInvoiceResponse>>(
            $"/api/purchase-invoices?siteId={siteId}&supplierId={supplierId}");
        Assert.NotNull(list);
        Assert.Contains(list.Items, x => x.Id == invoice.Id);

        var stock = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}");
        Assert.NotNull(stock);
        Assert.Empty(stock.Items);
    }

    [Fact]
    public async Task DuplicateSupplierInvoiceNumberIsBlocked()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materialIds) = await CreateMasters(client);
        var draft = NewInvoice(supplierId, siteId, materialIds);
        var first = await client.PostAsJsonAsync("/api/purchase-invoices", draft);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        draft.InvoiceNumber = draft.InvoiceNumber.ToLowerInvariant();

        var again = await client.PostAsJsonAsync("/api/purchase-invoices", draft);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task DuplicateMaterialsAndInvalidAmountsAreRejected()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materialIds) = await CreateMasters(client);
        var request = NewInvoice(supplierId, siteId, materialIds);

        request.Lines[1].MaterialId = request.Lines[0].MaterialId;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        request.Lines[1].MaterialId = materialIds[1];
        request.Lines[0].Quantity = 0;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        request.Lines[0].Quantity = 1;
        request.Lines[0].UnitPrice = -5;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        request.Lines[0].UnitPrice = 100;
        request.InvoiceDate = default;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);
    }

    [Fact]
    public async Task MissingOrInactiveReferencesAreRejected()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materialIds) = await CreateMasters(client);
        var request = NewInvoice(supplierId, siteId, materialIds);
        request.SupplierId = 99999999;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        request.SupplierId = supplierId;
        request.SiteId = 99999999;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        request.SiteId = siteId;
        request.Lines[0].MaterialId = 99999999;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        request.Lines[0].MaterialId = materialIds[0];
        await client.PatchAsJsonAsync($"/api/materials/{materialIds[0]}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        await client.PatchAsJsonAsync($"/api/materials/{materialIds[0]}/status",
            new StatusRequest { IsActive = true });
        await client.PatchAsJsonAsync($"/api/sites/{siteId}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);
    }

    [Fact]
    public async Task AccountantCanCreateViewerAndStoreKeeperCannot()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materialIds) = await CreateMasters(admin);
        var request = NewInvoice(supplierId, siteId, materialIds);

        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync("/api/purchase-invoices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        using var storeKeeper = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await storeKeeper.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        Assert.Equal(HttpStatusCode.Created,
            (await accountant.PostAsJsonAsync("/api/purchase-invoices", request)).StatusCode);

        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/purchase-invoices")).StatusCode);
    }


    [Fact]
    public async Task ReceivedInvoiceAddsStockAndBlocksDuplicateReceipt()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var request = NewInvoice(supplierId, siteId, materials);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices", request);
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);
        Assert.Equal("Draft", invoice.Status);

        var received = await client.PostAsync(
            $"/api/purchase-invoices/{invoice.Id}/receive", null);
        Assert.Equal(HttpStatusCode.Created, received.StatusCode);
        var receipt = await received.Content.ReadFromJsonAsync<PurchaseReceiptResponse>();
        Assert.NotNull(receipt);
        Assert.True(receipt.Id > 0);
        Assert.Equal(invoice.Id, receipt.PurchaseInvoiceId);
        Assert.Equal(invoice.Amount, receipt.Amount);

        var duplicate = await client.PostAsync(
            $"/api/purchase-invoices/{invoice.Id}/receive", null);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var receivedInvoice = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{invoice.Id}");
        Assert.NotNull(receivedInvoice);
        Assert.Equal("Received", receivedInvoice.Status);

        var receiptDetails = await client.GetFromJsonAsync<PurchaseReceiptResponse>(
            $"/api/purchase-invoices/receipts/{receipt.Id}");
        Assert.NotNull(receiptDetails);
        Assert.Equal(receipt.PurchaseInvoiceId, receiptDetails.PurchaseInvoiceId);

        var balances = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}");
        Assert.NotNull(balances);
        Assert.Equal(2, balances.Items.Count);
        Assert.Equal(10m, balances.Items.Single(x => x.MaterialId == materials[0]).Quantity);
        Assert.Equal(2m, balances.Items.Single(x => x.MaterialId == materials[1]).Quantity);
        Assert.Equal(100m, balances.Items.Single(x => x.MaterialId == materials[0]).AverageCost);

        var issue = await client.PostAsJsonAsync("/api/site-material-issues",
            new SiteMaterialIssueRequest
            {
                SiteId = siteId, MaterialId = materials[0], Quantity = 6,
                WorkFront = "Block A", IssuedTo = "Supervisor"
            });
        Assert.Equal(HttpStatusCode.Created, issue.StatusCode);
        var balanceAfterIssue = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={materials[0]}");
        Assert.NotNull(balanceAfterIssue);
        Assert.Equal(4m, Assert.Single(balanceAfterIssue.Items).Quantity);
    }

    [Fact]
    public async Task ReceiptCombinesOpeningStockAndPurchaseUnitCost()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var opening = await client.PostAsJsonAsync("/api/opening-stock",
            new OpeningStockRequest
            {
                SiteId = siteId, MaterialId = materials[0],
                Quantity = 5, UnitCost = 50
            });
        Assert.Equal(HttpStatusCode.Created, opening.StatusCode);

        var request = NewInvoice(supplierId, siteId, materials);
        request.Lines[0].Quantity = 5;
        request.Lines[0].UnitPrice = 150;
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices", request);
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);

        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);
        var balance = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={materials[0]}");
        Assert.NotNull(balance);
        var item = Assert.Single(balance.Items);
        Assert.Equal(10m, item.Quantity);
        Assert.Equal(100m, item.AverageCost);
        Assert.Equal(1000m, item.Value);
    }

    [Fact]
    public async Task ReceiptPermissionAndInactiveMaterialAreChecked()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(admin);
        var created = await admin.PostAsJsonAsync("/api/purchase-invoices",
            NewInvoice(supplierId, siteId, materials));
        var invoice = await created.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);

        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);

        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);

        await admin.PatchAsJsonAsync($"/api/materials/{materials[0]}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);

        await admin.PatchAsJsonAsync($"/api/materials/{materials[0]}/status",
            new StatusRequest { IsActive = true });
        using var store = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        Assert.Equal(HttpStatusCode.Created,
            (await store.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);
    }

    private static PurchaseInvoiceDraftRequest NewInvoice(
        int supplierId, int siteId, int[] materials) => new()
    {
        SupplierId = supplierId,
        SiteId = siteId,
        InvoiceNumber = $"INV-{Interlocked.Increment(ref _sequence):D6}",
        InvoiceDate = new DateOnly(2026, 11, 14),
        Notes = "Material request pending goods receipt",
        Lines =
        [
            new() { MaterialId = materials[0], Quantity = 10, UnitPrice = 100 },
            new() { MaterialId = materials[1], Quantity = 2, UnitPrice = 200 }
        ]
    };

    private static async Task<(int SupplierId, int SiteId, int[] MaterialIds)> CreateMasters(
        HttpClient client)
    {
        var sequence = Interlocked.Increment(ref _sequence);
        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers",
            new SupplierRequest
            {
                Code = $"PUR-SUP-{sequence}", Name = "Cement Traders",
                ContactName = "Sales", Phone = "9000000000", City = "Kanpur"
            });
        supplierResponse.EnsureSuccessStatusCode();
        var supplier = (await supplierResponse.Content.ReadFromJsonAsync<SupplierResponse>())!;

        var projectResponse = await client.PostAsJsonAsync("/api/projects",
            new ProjectRequest
            {
                Code = $"PUR-PRJ-{sequence}", Name = "Housing Construction",
                ClientName = "Owner", Location = "Kanpur",
                ManagerName = "Manager", ContractValue = 100000
            });
        projectResponse.EnsureSuccessStatusCode();
        var project = (await projectResponse.Content.ReadFromJsonAsync<ProjectResponse>())!;
        var siteResponse = await client.PostAsJsonAsync("/api/sites",
            new SiteRequest
            {
                ProjectId = project.Id, Code = $"PUR-SIT-{sequence}",
                Name = "Tower Site", Location = "Kanpur",
                SupervisorName = "Supervisor", WorkStage = "Foundation"
            });
        siteResponse.EnsureSuccessStatusCode();
        var site = (await siteResponse.Content.ReadFromJsonAsync<SiteResponse>())!;

        var materialIds = new List<int>();
        for (var i = 1; i <= 2; i++)
        {
            var response = await client.PostAsJsonAsync("/api/materials",
                new MaterialRequest
                {
                    Code = $"PUR-MAT-{sequence}-{i}", Name = $"Material {i}",
                    Category = "Civil", Unit = "Bag",
                    StandardRate = 100, ReorderLevel = 10
                });
            response.EnsureSuccessStatusCode();
            var material = (await response.Content.ReadFromJsonAsync<MaterialResponse>())!;
            materialIds.Add(material.Id);
        }
        return (supplier.Id, site.Id, materialIds.ToArray());
    }
}
