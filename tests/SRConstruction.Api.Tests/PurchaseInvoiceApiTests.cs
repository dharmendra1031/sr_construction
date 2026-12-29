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
    public async Task SaveAndReceivePostsOnceAndRequiresBothExistingPermissions()
    {
        using var client = _factory.CreateAuthenticatedClient();
        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        using var storekeeper = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = NewInvoice(supplierId, siteId, materials);
        draft.ReceiveNow = true;
        var path = "/api/purchase-invoices";
        Assert.Equal(HttpStatusCode.Forbidden, (await accountant.PostAsJsonAsync(path, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await storekeeper.PostAsJsonAsync(path, draft)).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<PagedResult<PurchaseInvoiceResponse>>(
            $"{path}?supplierId={supplierId}&siteId={siteId}"))!.Items);
        Assert.Empty((await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}"))!.Items);

        var created = await client.PostAsJsonAsync(path, draft);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var posted = (await created.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        Assert.Equal("Received", posted.Status);
        Assert.Equal(1400m, posted.Amount);
        Assert.Equal(1400m, posted.Outstanding);
        var balances = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}"))!.Items;
        Assert.Equal(10m, balances.Single(x => x.MaterialId == materials[0]).Quantity);
        Assert.Equal(2m, balances.Single(x => x.MaterialId == materials[1]).Quantity);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"{path}/{posted.Id}/receive", null)).StatusCode);
        Assert.Equal(1, (await client.GetFromJsonAsync<PagedResult<PurchaseInvoiceResponse>>(
            $"{path}?supplierId={supplierId}&siteId={siteId}"))!.Total);
        Assert.Equal(10m, (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}"))!.Items.Single(x => x.MaterialId == materials[0]).Quantity);
    }

    [Fact]
    public async Task SaveAndReceiveOnDraftEditUsesLatestVersionAndRollsBackInvalidRequest()
    {
        using var client = _factory.CreateAuthenticatedClient();
        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = NewInvoice(supplierId, siteId, materials);
        var created = await client.PostAsJsonAsync("/api/purchase-invoices", draft);
        created.EnsureSuccessStatusCode();
        var saved = (await created.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        var path = $"/api/purchase-invoices/{saved.Id}";
        draft.ReceiveNow = true;
        draft.Lines.RemoveAt(1);
        draft.Lines[0].Quantity = 7;
        draft.Lines[0].UnitPrice = 125;
        Assert.Equal(HttpStatusCode.Forbidden, (await accountant.PutAsJsonAsync(path, draft)).StatusCode);
        client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", "\"stale\"");
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, draft)).StatusCode);
        client.DefaultRequestHeaders.Remove("If-Match");
        client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", "\"" + saved.DraftVersion + "\"");
        draft.Lines[0].Quantity = 1.0001m;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, draft)).StatusCode);
        var unchanged = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>(path))!;
        Assert.Equal("Draft", unchanged.Status);
        Assert.Equal(saved.Amount, unchanged.Amount);
        Assert.Null(unchanged.Outstanding);
        Assert.Equal(2, unchanged.Lines.Count);
        Assert.Empty((await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}"))!.Items);
        draft.Lines[0].Quantity = 7;
        var response = await client.PutAsJsonAsync(path, draft);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var posted = (await response.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        Assert.Equal(saved.Id, posted.Id);
        Assert.Equal("Received", posted.Status);
        Assert.Equal(875m, posted.Outstanding);
        Assert.Single(posted.Lines);
        Assert.Equal(7m, Assert.Single((await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}"))!.Items).Quantity);
    }

    [Fact]
    public async Task DraftEditReusesInvoiceAndBlocksStaleReceiptAndReceivedEdit()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = NewInvoice(supplierId, siteId, materials);
        var created = await client.PostAsJsonAsync("/api/purchase-invoices", draft);
        created.EnsureSuccessStatusCode();
        var invoice = (await created.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        var path = $"/api/purchase-invoices/{invoice.Id}";
        Assert.False(string.IsNullOrEmpty(invoice.DraftVersion));
        draft.Lines.RemoveAt(1);
        draft.Lines[0].Quantity = 7;
        draft.Lines[0].UnitPrice = 125;
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PutAsJsonAsync(path, draft)).StatusCode);
        client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", "\"" + invoice.DraftVersion + "\"");
        var updated = await client.PutAsJsonAsync(path, draft);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var saved = (await updated.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        Assert.Equal(invoice.Id, saved.Id);
        Assert.Equal(invoice.CreatedUtc, saved.CreatedUtc);
        Assert.Equal("Draft", saved.Status);
        Assert.Equal(875m, saved.Amount);
        Assert.Null(saved.Outstanding);
        Assert.Single(saved.Lines);
        Assert.Equal(invoice.Lines.Single(x => x.MaterialId == materials[0]).Id, saved.Lines[0].Id);
        Assert.NotEqual(invoice.DraftVersion, saved.DraftVersion);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(path + "/receive", null)).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}"))!.Items);
        client.DefaultRequestHeaders.Remove("If-Match");
        client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", "\"" + saved.DraftVersion + "\"");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync(path + "/receive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, draft)).StatusCode);
        var received = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>(path))!;
        Assert.Equal(875m, received.Outstanding);
        var balance = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}"))!;
        Assert.Equal(7m, Assert.Single(balance.Items).Quantity);
    }

    [Fact]
    public async Task CancelledDraftRetainsHistoryReleasesMastersAndAllowsCorrectedInvoice()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = NewInvoice(supplierId, siteId, materials);
        var created = await client.PostAsJsonAsync("/api/purchase-invoices", draft);
        created.EnsureSuccessStatusCode();
        var invoice = (await created.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        var path = $"/api/purchase-invoices/{invoice.Id}";
        var cancellation = new PurchaseDraftCancellationRequest { Reason = " Incorrect order " };
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(path + "/cancel", cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path + "/cancel", new PurchaseDraftCancellationRequest { Reason = " " })).StatusCode);
        var supplierStatus = $"/api/suppliers/{supplierId}/status";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(supplierStatus, new StatusRequest { IsActive = false })).StatusCode);
        var cancelled = await client.PostAsJsonAsync(path + "/cancel", cancellation);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var saved = (await cancelled.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        Assert.Equal("Cancelled", saved.Status);
        Assert.Equal(invoice.Id, saved.Id);
        Assert.Equal(invoice.Amount, saved.Amount);
        Assert.Equal("Incorrect order", saved.CancellationReason);
        Assert.NotNull(saved.CancelledUtc);
        Assert.NotNull(saved.CancelledByUserId);
        Assert.Null(saved.Outstanding);
        Assert.Null(saved.DraftVersion);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(path + "/receive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path + "/cancel", cancellation)).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>($"/api/stock/balances?siteId={siteId}"))!.Items);
        Assert.Empty((await client.GetFromJsonAsync<PagedResult<SupplierLedgerEntryResponse>>($"/api/supplier-ledger?supplierId={supplierId}"))!.Items);
        Assert.Equal(0, (await client.GetFromJsonAsync<PagedResult<PurchaseInvoiceResponse>>($"/api/purchase-invoices?supplierId={supplierId}&status=Draft"))!.Total);
        Assert.Equal(1, (await client.GetFromJsonAsync<PagedResult<PurchaseInvoiceResponse>>($"/api/purchase-invoices?supplierId={supplierId}&status=Cancelled"))!.Total);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync(supplierStatus, new StatusRequest { IsActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync(supplierStatus, new StatusRequest { IsActive = true })).StatusCode);
        var recreated = await client.PostAsJsonAsync("/api/purchase-invoices", draft);
        Assert.Equal(HttpStatusCode.Created, recreated.StatusCode);
        var replacement = (await recreated.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        Assert.NotEqual(invoice.Id, replacement.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/purchase-invoices", draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync($"/api/purchase-invoices/{replacement.Id}/receive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/purchase-invoices/{replacement.Id}/cancel", cancellation)).StatusCode);
    }

    [Fact]
    public async Task SupplierWithPendingPurchaseDraftCannotDeactivateButPostedPayableRemainsValid()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var created = await client.PostAsJsonAsync("/api/purchase-invoices", NewInvoice(supplierId, siteId, materials));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var invoice = (await created.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        var statusUrl = $"/api/suppliers/{supplierId}/status";
        var deactivate = await client.PatchAsJsonAsync(statusUrl, new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict, deactivate.StatusCode);
        Assert.Contains("pending purchase invoices", await deactivate.Content.ReadAsStringAsync());
        Assert.True((await client.GetFromJsonAsync<SupplierResponse>($"/api/suppliers/{supplierId}"))!.IsActive);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync(statusUrl, new StatusRequest { IsActive = false })).StatusCode);
        var received = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{invoice.Id}"))!;
        Assert.Equal(invoice.Amount, received.Outstanding);
    }

    [Fact]
    public async Task SiteWithPendingPurchaseDraftCannotDeactivateOrChangeProject()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/purchase-invoices", NewInvoice(supplierId, siteId, materials))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PatchAsJsonAsync($"/api/sites/{siteId}/status", new StatusRequest { IsActive = false })).StatusCode);
        var site = (await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}"))!;
        Assert.True(site.IsActive);
        var response = await client.PostAsJsonAsync("/api/projects", new ProjectRequest
        {
            Code = "PEND-" + Guid.NewGuid().ToString("N")[..16], Name = "Other Project",
            CustomerId = await ProjectClientTestData.CreateAsync(client, "Other Client"),
            Location = "Kanpur", ManagerName = "Manager"
        });
        response.EnsureSuccessStatusCode();
        var project = (await response.Content.ReadFromJsonAsync<ProjectResponse>())!;
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PutAsJsonAsync($"/api/sites/{siteId}", new SiteRequest
            {
                ProjectId = project.Id, Code = site.Code, Name = site.Name, Location = site.Location,
                SupervisorName = site.SupervisorName, WorkStage = site.WorkStage
            })).StatusCode);
        Assert.Equal(site.ProjectId, (await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}"))!.ProjectId);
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
    public async Task ReceiptPermissionAndPendingMaterialDraftProtection()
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

        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PatchAsJsonAsync($"/api/materials/{materials[0]}/status",
                new StatusRequest { IsActive = false })).StatusCode);
        var material = (await admin.GetFromJsonAsync<MaterialResponse>($"/api/materials/{materials[0]}"))!;
        Assert.True(material.IsActive);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PutAsJsonAsync($"/api/materials/{materials[0]}", new MaterialRequest
            {
                Code = material.Code, Name = material.Name, Category = material.Category,
                Unit = "MT", StandardRate = material.StandardRate, ReorderLevel = material.ReorderLevel
            })).StatusCode);
        using var store = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        Assert.Equal(HttpStatusCode.Created,
            (await store.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);
    }


    [Fact]
    public async Task ReceiptAcceptsCaseOnlyMaterialUnitCorrectionAndPreservesInvoiceUnit()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices", NewInvoice(supplierId, siteId, materials));
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);
        var invoice = (await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        var material = (await client.GetFromJsonAsync<MaterialResponse>($"/api/materials/{materials[0]}"))!;
        var originalUnit = invoice.Lines.Single(x => x.MaterialId == material.Id).Unit;
        Assert.Equal("Bag", originalUnit);
        var update = new MaterialRequest
        {
            Code = material.Code, Name = material.Name, Category = material.Category,
            Unit = "BAG", StandardRate = material.StandardRate, ReorderLevel = material.ReorderLevel
        };
        Assert.Equal(HttpStatusCode.OK,
            (await client.PutAsJsonAsync($"/api/materials/{material.Id}", update)).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);
        var saved = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{invoice.Id}"))!;
        Assert.Equal(originalUnit, saved.Lines.Single(x => x.MaterialId == material.Id).Unit);
        var stock = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={material.Id}"))!;
        Assert.Equal(10m, Assert.Single(stock.Items).Quantity);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);
    }

    [Theory]
    [InlineData("/api/purchase-invoices")]
    [InlineData("/api/purchase-history")]
    [InlineData("/api/purchase-history/invoices")]
    [InlineData("/api/purchase-returns")]
    [InlineData("/api/purchase-returns/vouchers")]
    public async Task PurchaseRegistersRejectOverflowingPagination(string path)
    {
        using var client = _factory.CreateAuthenticatedClient();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync(path + "?page=2147483647&pageSize=100")).StatusCode);
    }

    [Fact]
    public async Task PurchaseDraftRejectsNullLineWithoutPosting()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = NewInvoice(supplierId, siteId, materials);
        draft.Lines.Add(null!);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/purchase-invoices", draft)).StatusCode);
        var invoices = (await client.GetFromJsonAsync<PagedResult<PurchaseInvoiceResponse>>(
            $"/api/purchase-invoices?supplierId={supplierId}"))!;
        Assert.Equal(0, invoices.Total);
    }

    [Fact]
    public async Task ReceivedInvoiceSupportsPartialAndFinalPayment()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices",
            NewInvoice(supplierId, siteId, materials));
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);

        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/purchase-payments", new PurchasePaymentRequest
            {
                PurchaseInvoiceId = invoice.Id, Amount = 1,
                PaymentDate = new DateOnly(2026, 11, 14),
                Method = "Cash", Reference = "EARLY"
            })).StatusCode);

        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);

        var first = await client.PostAsJsonAsync("/api/purchase-payments",
            new PurchasePaymentRequest
            {
                PurchaseInvoiceId = invoice.Id, Amount = 450,
                PaymentDate = new DateOnly(2026, 11, 14),
                Method = "BankTransfer", Reference = "bank-450"
            });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var payment = await first.Content.ReadFromJsonAsync<PurchasePaymentResponse>();
        Assert.NotNull(payment);
        Assert.True(payment.Id > 0);
        Assert.Equal("BANK-450", payment.Reference);

        var outstanding = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{invoice.Id}");
        Assert.NotNull(outstanding);
        Assert.Equal("Received", outstanding.Status);
        Assert.Equal(invoice.Amount - 450m, outstanding.Outstanding);

        var tooMuch = await client.PostAsJsonAsync("/api/purchase-payments",
            new PurchasePaymentRequest
            {
                PurchaseInvoiceId = invoice.Id, Amount = invoice.Amount,
                PaymentDate = new DateOnly(2026, 11, 14),
                Method = "Cash", Reference = "OVERPAY"
            });
        Assert.Equal(HttpStatusCode.Conflict, tooMuch.StatusCode);

        var duplicate = await client.PostAsJsonAsync("/api/purchase-payments",
            new PurchasePaymentRequest
            {
                PurchaseInvoiceId = invoice.Id, Amount = 1,
                PaymentDate = new DateOnly(2026, 11, 14),
                Method = "BankTransfer", Reference = "BANK-450"
            });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var remaining = invoice.Amount - 450m;
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/purchase-payments", new PurchasePaymentRequest
            {
                PurchaseInvoiceId = invoice.Id, Amount = remaining,
                PaymentDate = new DateOnly(2026, 11, 14),
                Method = "Cash", Reference = "FINAL"
            })).StatusCode);

        var paidInvoice = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{invoice.Id}");
        Assert.NotNull(paidInvoice);
        Assert.Equal(0m, paidInvoice.Outstanding);

        var list = await client.GetFromJsonAsync<PagedResult<PurchasePaymentResponse>>(
            $"/api/purchase-payments?purchaseInvoiceId={invoice.Id}");
        Assert.NotNull(list);
        Assert.Equal(2, list.Items.Count);

        var suppliers = await client.GetFromJsonAsync<PagedResult<SupplierOutstandingResponse>>(
            "/api/supplier-outstanding?search=Cement");
        Assert.NotNull(suppliers);
        var supplier = Assert.Single(suppliers.Items, x => x.SupplierId == supplierId);
        Assert.Equal(invoice.Amount, supplier.Invoiced);
        Assert.Equal(invoice.Amount, supplier.Paid);
        Assert.Equal(0m, supplier.Outstanding);
    }

    [Fact]
    public async Task PaymentsValidateAmountsAndPermissions()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(admin);
        var draft = await admin.PostAsJsonAsync("/api/purchase-invoices",
            NewInvoice(supplierId, siteId, materials));
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);
        await admin.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null);

        var request = new PurchasePaymentRequest
        {
            PurchaseInvoiceId = invoice.Id, Amount = 10,
            PaymentDate = new DateOnly(2026, 11, 14),
            Method = "Cash", Reference = "CASH-10"
        };

        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/purchase-payments", request)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync("/api/purchase-payments")).StatusCode);

        using var keeper = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await keeper.PostAsJsonAsync("/api/purchase-payments", request)).StatusCode);

        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        request.Amount = 10.123m;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await accountant.PostAsJsonAsync("/api/purchase-payments", request)).StatusCode);
        request.Amount = 0;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await accountant.PostAsJsonAsync("/api/purchase-payments", request)).StatusCode);

        request.Amount = 10;
        request.Reference = "   ";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await accountant.PostAsJsonAsync("/api/purchase-payments", request)).StatusCode);
        request.Reference = "CASH-10";
        Assert.Equal(HttpStatusCode.Created,
            (await accountant.PostAsJsonAsync("/api/purchase-payments", request)).StatusCode);
    }


    [Fact]
    public async Task ReceiptLocksMaterialUnitAndSiteProjectAndPreventsLateOpening()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices",
            NewInvoice(supplierId, siteId, materials));
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);

        var lateOpening = await client.PostAsJsonAsync("/api/opening-stock",
            new OpeningStockRequest
            {
                SiteId = siteId, MaterialId = materials[0],
                Quantity = 5, UnitCost = 100
            });
        Assert.Equal(HttpStatusCode.Conflict, lateOpening.StatusCode);

        var material = await client.GetFromJsonAsync<MaterialResponse>(
            $"/api/materials/{materials[0]}");
        Assert.NotNull(material);
        var changedUnit = await client.PutAsJsonAsync(
            $"/api/materials/{materials[0]}", new MaterialRequest
            {
                Code = material.Code, Name = material.Name,
                Category = material.Category, Unit = "MT",
                StandardRate = material.StandardRate,
                ReorderLevel = material.ReorderLevel
            });
        Assert.Equal(HttpStatusCode.Conflict, changedUnit.StatusCode);

        var site = await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}");
        Assert.NotNull(site);
        var newProject = await client.PostAsJsonAsync("/api/projects", new ProjectRequest
        {
            Code = $"LOCK-PRJ-{Interlocked.Increment(ref _sequence)}",
            Name = "Other Project", CustomerId = await ProjectClientTestData.CreateAsync(client, "Client"), Location = "Kanpur",
            ManagerName = "Manager", ContractValue = 10000
        });
        newProject.EnsureSuccessStatusCode();
        var project = await newProject.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);
        var changedProject = await client.PutAsJsonAsync($"/api/sites/{siteId}",
            new SiteRequest
            {
                ProjectId = project.Id, Code = site.Code, Name = site.Name,
                Location = site.Location, SupervisorName = site.SupervisorName,
                WorkStage = site.WorkStage
            });
        Assert.Equal(HttpStatusCode.Conflict, changedProject.StatusCode);
    }


    [Fact]
    public async Task PurchaseReturnReducesStockAndSupplierOutstanding()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices",
            NewInvoice(supplierId, siteId, materials));
        draft.EnsureSuccessStatusCode();
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);

        var line = invoice.Lines.Single(x => x.MaterialId == materials[0]);
        var posted = await client.PostAsJsonAsync("/api/purchase-returns",
            new PurchaseReturnRequest
            {
                PurchaseInvoiceLineId = line.Id, Quantity = 3,
                Reason = "Damaged bags returned to vendor"
            });
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var result = await posted.Content.ReadFromJsonAsync<PurchaseReturnResponse>();
        Assert.NotNull(result);
        Assert.True(result.Id > 0);
        Assert.Equal(300m, result.Amount);
        Assert.Equal(invoice.Id, result.PurchaseInvoiceId);

        var invoiceAfter = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{invoice.Id}");
        Assert.NotNull(invoiceAfter);
        Assert.Equal(300m, invoiceAfter.ReturnedAmount);
        Assert.Equal(invoice.Amount - 300m, invoiceAfter.Outstanding);
        var lineAfter = invoiceAfter.Lines.Single(x => x.Id == line.Id);
        Assert.Equal(3m, lineAfter.ReturnedQuantity);
        Assert.Equal(7m, lineAfter.ReturnableQuantity);

        var balance = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={materials[0]}");
        Assert.NotNull(balance);
        Assert.Equal(7m, Assert.Single(balance.Items).Quantity);

        var outstanding = await client.GetFromJsonAsync<PagedResult<SupplierOutstandingResponse>>(
            "/api/supplier-outstanding?search=Cement");
        Assert.NotNull(outstanding);
        var supplier = Assert.Single(outstanding.Items, x => x.SupplierId == supplierId);
        Assert.Equal(invoice.Amount - 300m, supplier.Invoiced);
        Assert.Equal(invoice.Amount - 300m, supplier.Outstanding);

        var history = await client.GetFromJsonAsync<PagedResult<PurchaseReturnResponse>>(
            $"/api/purchase-returns?purchaseInvoiceId={invoice.Id}");
        Assert.NotNull(history);
        Assert.Equal(result.Id, Assert.Single(history.Items).Id);
    }

    [Fact]
    public async Task ReturnsCannotExceedPurchasedQuantityOrAvailableStock()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices",
            NewInvoice(supplierId, siteId, materials));
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);
        var lineId = invoice.Lines.Single(x => x.MaterialId == materials[0]).Id;

        var request = new PurchaseReturnRequest
        {
            PurchaseInvoiceLineId = lineId,
            Quantity = 1, Reason = "Incorrect product"
        };

        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null))
                .StatusCode);

        request.Quantity = 11;
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);

        var issue = await client.PostAsJsonAsync("/api/site-material-issues",
            new SiteMaterialIssueRequest
            {
                SiteId = siteId, MaterialId = materials[0],
                Quantity = 8, WorkFront = "Block A", IssuedTo = "Foreman"
            });
        Assert.Equal(HttpStatusCode.Created, issue.StatusCode);

        request.Quantity = 3;
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);
        request.Quantity = 2;
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);

        request.Quantity = 1;
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);

        var balance = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={materials[0]}");
        Assert.NotNull(balance);
        Assert.Equal(0m, Assert.Single(balance.Items).Quantity);
    }

    [Fact]
    public async Task ReturnCannotCreateOverpaymentWithoutRefund()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices",
            NewInvoice(supplierId, siteId, materials));
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);
        var lineId = invoice.Lines.Single(x => x.MaterialId == materials[0]).Id;
        await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null);

        var paid = await client.PostAsJsonAsync("/api/purchase-payments",
            new PurchasePaymentRequest
            {
                PurchaseInvoiceId = invoice.Id,
                Amount = invoice.Amount - 100m, Method = "Cash",
                Reference = "ADVANCE", PaymentDate = new DateOnly(2026, 11, 14)
            });
        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);

        var request = new PurchaseReturnRequest
        {
            PurchaseInvoiceLineId = lineId, Quantity = 2, Reason = "Supplier return"
        };
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);

        request.Quantity = 1;
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);
        var after = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{invoice.Id}");
        Assert.NotNull(after);
        Assert.Equal(0m, after.Outstanding);
    }

    [Fact]
    public async Task ReturnsRequireAdminAndValidQuantity()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(admin);
        var draft = await admin.PostAsJsonAsync("/api/purchase-invoices",
            NewInvoice(supplierId, siteId, materials));
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);
        var lineId = invoice.Lines[0].Id;
        await admin.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null);

        var request = new PurchaseReturnRequest
        {
            PurchaseInvoiceLineId = lineId, Quantity = 1, Reason = "Verified return"
        };
        using var keeper = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await keeper.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await accountant.GetAsync("/api/purchase-returns")).StatusCode);

        request.Quantity = 0.0001m;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);
        request.Quantity = 1;
        request.Reason = "   ";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/purchase-returns", request)).StatusCode);
    }


    [Fact]
    public async Task PurchaseHistoryIncludesOnlyReceivedMaterialsAndNetReturns()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices",
            NewInvoice(supplierId, siteId, materials));
        draft.EnsureSuccessStatusCode();
        var invoice = await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>();
        Assert.NotNull(invoice);

        var before = await client.GetFromJsonAsync<PagedResult<PurchaseHistoryResponse>>(
            $"/api/purchase-history?supplierId={supplierId}");
        Assert.NotNull(before);
        Assert.Empty(before.Items);

        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(
                $"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);

        var line = invoice.Lines.Single(x => x.MaterialId == materials[0]);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/purchase-returns",
                new PurchaseReturnRequest
                {
                    PurchaseInvoiceLineId = line.Id,
                    Quantity = 3, Reason = "Supplier material defect"
                })).StatusCode);

        var history = await client.GetFromJsonAsync<PagedResult<PurchaseHistoryResponse>>(
            $"/api/purchase-history?siteId={siteId}&supplierId={supplierId}");
        Assert.NotNull(history);
        Assert.Equal(2, history.Total);
        var returned = history.Items.Single(x => x.MaterialId == materials[0]);
        Assert.Equal(10m, returned.Quantity);
        Assert.Equal(3m, returned.ReturnedQuantity);
        Assert.Equal(7m, returned.NetQuantity);
        Assert.Equal(1000m, returned.GrossAmount);
        Assert.Equal(300m, returned.ReturnedAmount);
        Assert.Equal(700m, returned.NetAmount);
        Assert.Equal(invoice.Id, returned.PurchaseInvoiceId);
        Assert.Equal((await client.GetFromJsonAsync<SupplierResponse>($"/api/suppliers/{supplierId}"))!.Name, returned.SupplierName);

        var filtered = await client.GetFromJsonAsync<PagedResult<PurchaseHistoryResponse>>(
            $"/api/purchase-history?materialId={materials[0]}&fromDate=2026-11-14&toDate=2026-11-14&search={invoice.InvoiceNumber}");
        Assert.NotNull(filtered);
        Assert.Equal(returned.Id, Assert.Single(filtered.Items).Id);

        var secondPage = await client.GetFromJsonAsync<PagedResult<PurchaseHistoryResponse>>(
            $"/api/purchase-history?siteId={siteId}&page=2&pageSize=1");
        Assert.NotNull(secondPage);
        Assert.Equal(2, secondPage.Total);
        Assert.Single(secondPage.Items);
    }

    [Fact]
    public async Task PurchaseHistoryRejectsInvalidDateRangeAndRequiresLogin()
    {
        using var client = _factory.CreateAuthenticatedClient();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync(
                "/api/purchase-history?fromDate=2026-11-20&toDate=2026-11-01"))
                .StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/purchase-history?pageSize=101")).StatusCode);

        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/purchase-history")).StatusCode);
    }

    [Fact]
    public async Task ReportPostingAndClosingUseSameMixedStockBalance()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var materialId = materials[0];
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/opening-stock", new OpeningStockRequest
            {
                SiteId = siteId, MaterialId = materialId, Quantity = 20, UnitCost = 80
            })).StatusCode);
        var request = NewInvoice(supplierId, siteId, materials);
        request.Lines.RemoveAt(1);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices", request);
        draft.EnsureSuccessStatusCode();
        var invoice = (await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/purchase-returns", new PurchaseReturnRequest
            {
                PurchaseInvoiceLineId = Assert.Single(invoice.Lines).Id,
                Quantity = 2, Reason = "Verified supplier return"
            })).StatusCode);
        var issue = new SiteMaterialIssueRequest
        {
            SiteId = siteId, MaterialId = materialId, Quantity = 5,
            WorkFront = "Foundation", IssuedTo = "Supervisor"
        };
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/site-material-issues", issue)).StatusCode);
        var adjustment = await client.PostAsJsonAsync("/api/stock-adjustments",
            new StockAdjustmentRequest
            {
                SiteId = siteId, MaterialId = materialId, PhysicalQuantity = 22,
                Reason = "Verified physical count"
            });
        Assert.Equal(HttpStatusCode.Created, adjustment.StatusCode);
        var adjusted = (await adjustment.Content.ReadFromJsonAsync<StockAdjustmentResponse>())!;
        Assert.Equal(23m, adjusted.BookQuantity);

        var report = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={materialId}"))!;
        var balance = Assert.Single(report.Items);
        Assert.Equal(22m, balance.Quantity);
        Assert.Equal(85.71m, balance.AverageCost);
        // Posted issue and adjustment each round their cost to a cent.
        Assert.Equal(1885.72m, balance.Value);
        var close = new StatusRequest { IsActive = false };
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PatchAsJsonAsync($"/api/sites/{siteId}/status", close)).StatusCode);
        issue.Quantity = 22.001m;
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/site-material-issues", issue)).StatusCode);
        issue.Quantity = 22m;
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/site-material-issues", issue)).StatusCode);
        report = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={materialId}"))!;
        Assert.Equal(0m, Assert.Single(report.Items).Quantity);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PatchAsJsonAsync($"/api/sites/{siteId}/status", close)).StatusCode);
    }

    [Fact]
    public async Task WarehousePurchaseReceiptAndReturnUseSameStockAndPayable()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var warehouseResult = await client.PostAsJsonAsync("/api/warehouses", new WarehouseRequest
        {
            Code = "WH-" + Guid.NewGuid().ToString("N")[..12],
            Name = "Main Godown " + Guid.NewGuid().ToString("N")[..8], Location = "Kanpur"
        });
        warehouseResult.EnsureSuccessStatusCode();
        var warehouse = (await warehouseResult.Content.ReadFromJsonAsync<WarehouseResponse>())!;
        var request = NewInvoice(supplierId, siteId, materials);
        request.SiteId = null;
        request.WarehouseId = warehouse.Id;
        request.Lines.RemoveAt(1);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices", request);
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);
        var invoice = (await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        Assert.Null(invoice.SiteId);
        Assert.Equal(warehouse.Id, invoice.WarehouseId);
        var deactivation = await client.PatchAsJsonAsync($"/api/warehouses/{warehouse.Id}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict, deactivation.StatusCode);
        Assert.Contains("pending purchase invoices", await deactivation.Content.ReadAsStringAsync());
        Assert.True((await client.GetFromJsonAsync<WarehouseResponse>($"/api/warehouses/{warehouse.Id}"))!.IsActive);
        var balancesUrl = $"/api/stock/balances?warehouseId={warehouse.Id}&materialId={materials[0]}";
        Assert.Empty((await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(balancesUrl))!.Items);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);
        var balance = Assert.Single((await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(balancesUrl))!.Items);
        Assert.Equal(10m, balance.Quantity);
        Assert.Equal(1000m, balance.Value);
        var returned = await client.PostAsJsonAsync("/api/purchase-returns", new PurchaseReturnRequest
        {
            PurchaseInvoiceLineId = Assert.Single(invoice.Lines).Id,
            Quantity = 2, Reason = "Return excess material"
        });
        Assert.Equal(HttpStatusCode.Created, returned.StatusCode);
        invoice = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{invoice.Id}"))!;
        Assert.Equal(800m, invoice.Outstanding);
        balance = Assert.Single((await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(balancesUrl))!.Items);
        Assert.Equal(8m, balance.Quantity);
        Assert.Equal(800m, balance.Value);
        var history = (await client.GetFromJsonAsync<PagedResult<PurchaseHistoryResponse>>($"/api/purchase-history?warehouseId={warehouse.Id}"))!;
        Assert.Equal(8m, Assert.Single(history.Items).NetQuantity);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/opening-stock", new OpeningStockRequest
            {
                WarehouseId = warehouse.Id, MaterialId = materials[0], Quantity = 1, UnitCost = 100
            })).StatusCode);
    }

    [Fact]
    public async Task ReturnVoucherPostsAtomicallyAndAppearsOnceInSupplierLedger()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices", NewInvoice(supplierId, siteId, materials));
        draft.EnsureSuccessStatusCode();
        var invoice = (await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).EnsureSuccessStatusCode();
        var first = invoice.Lines.Single(x => x.MaterialId == materials[0]);
        var second = invoice.Lines.Single(x => x.MaterialId == materials[1]);
        var request = new PurchaseReturnVoucherRequest
        {
            PurchaseInvoiceId = invoice.Id, RequestId = Guid.NewGuid(), Reason = "Verified supplier return",
            Lines = [new() { PurchaseInvoiceLineId = first.Id, Quantity = 3 }, new() { PurchaseInvoiceLineId = second.Id, Quantity = 3 }]
        };
        const string url = "/api/purchase-returns/vouchers";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        var balance = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>($"/api/stock/balances?siteId={siteId}"))!;
        Assert.Equal(10m, balance.Items.Single(x => x.MaterialId == materials[0]).Quantity);
        Assert.Equal(2m, balance.Items.Single(x => x.MaterialId == materials[1]).Quantity);
        request.Lines[1].Quantity = 1;
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(url, request)).StatusCode);
        var response = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var voucher = (await response.Content.ReadFromJsonAsync<PurchaseReturnVoucherResponse>())!;
        Assert.Equal(500m, voucher.Amount);
        Assert.Equal(2, voucher.Lines.Count);
        var retry = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(voucher.Id, (await retry.Content.ReadFromJsonAsync<PurchaseReturnVoucherResponse>())!.Id);
        request.Lines[0].Quantity = 4;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        invoice = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{invoice.Id}"))!;
        Assert.Equal(900m, invoice.Outstanding);
        balance = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>($"/api/stock/balances?siteId={siteId}"))!;
        Assert.Equal(7m, balance.Items.Single(x => x.MaterialId == materials[0]).Quantity);
        Assert.Equal(1m, balance.Items.Single(x => x.MaterialId == materials[1]).Quantity);
        var register = (await client.GetFromJsonAsync<PagedResult<PurchaseReturnVoucherResponse>>($"{url}?purchaseInvoiceId={invoice.Id}&pageSize=1"))!;
        Assert.Equal(1, register.Total);
        Assert.Equal(2, Assert.Single(register.Items).Lines.Count);
        var site = (await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}"))!;
        foreach (var filter in new[] { $"search=RET-{voucher.Id:D6}", $"search={invoice.InvoiceNumber}",
            "search=Material%202", $"projectId={site.ProjectId}" })
        {
            var filtered = (await client.GetFromJsonAsync<PagedResult<PurchaseReturnVoucherResponse>>(
                $"{url}?purchaseInvoiceId={invoice.Id}&{filter}&pageSize=1"))!;
            Assert.Equal(1, filtered.Total);
            Assert.Equal(voucher.Id, Assert.Single(filtered.Items).Id);
            Assert.Equal(2, filtered.Items[0].Lines.Count);
            Assert.Equal(500m, filtered.Items[0].Amount);
        }
        var excluded = (await client.GetFromJsonAsync<PagedResult<PurchaseReturnVoucherResponse>>(
            $"{url}?purchaseInvoiceId={invoice.Id}&projectId={int.MaxValue}"))!;
        Assert.Empty(excluded.Items);
        var notFound = (await client.GetFromJsonAsync<PagedResult<PurchaseReturnVoucherResponse>>(
            $"{url}?purchaseInvoiceId={invoice.Id}&search=NO-SUCH-RETURN"))!;
        Assert.Empty(notFound.Items);
        var ledger = (await client.GetFromJsonAsync<PagedResult<SupplierLedgerEntryResponse>>($"/api/supplier-ledger?supplierId={supplierId}"))!;
        Assert.Equal(500m, Assert.Single(ledger.Items.Where(x => x.Type == "Purchase Return")).Debit);
    }

    [Fact]
    public async Task PurchaseHistoryInvoiceModePagesWholeInvoicesAndPreservesMaterialView()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices", NewInvoice(supplierId, siteId, materials));
        draft.EnsureSuccessStatusCode();
        var invoice = (await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).EnsureSuccessStatusCode();
        var line = invoice.Lines.Single(x => x.MaterialId == materials[0]);
        (await client.PostAsJsonAsync("/api/purchase-returns", new PurchaseReturnRequest
        { PurchaseInvoiceLineId = line.Id, Quantity = 3, Reason = "Return" })).EnsureSuccessStatusCode();
        var filter = $"?siteId={siteId}&materialId={materials[0]}&pageSize=1";
        var grouped = (await client.GetFromJsonAsync<PagedResult<PurchaseHistoryInvoiceResponse>>("/api/purchase-history/invoices"+filter))!;
        Assert.Equal(1, grouped.Total);
        var row = Assert.Single(grouped.Items);
        Assert.Equal(invoice.Id, row.Id);
        Assert.Equal(2, row.LineCount);
        Assert.Equal(1400m, row.GrossAmount);
        Assert.Equal(300m, row.ReturnedAmount);
        Assert.Equal(1100m, row.NetAmount);
        var details = (await client.GetFromJsonAsync<PagedResult<PurchaseHistoryResponse>>("/api/purchase-history"+filter))!;
        Assert.Equal(1, details.Total);
        Assert.Equal(700m, Assert.Single(details.Items).NetAmount);
    }

    [Theory]
    [InlineData(300, 450)]
    [InlineData(350, 350)]
    public async Task FullInventoryLifecycle_ReconcilesQuantityValueAndSourceVouchers(int openingRate, int purchaseRate)
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var materialId = materials[0];
        var warehouseResponse = await client.PostAsJsonAsync("/api/warehouses", new WarehouseRequest
        {
            Code = "REC-" + Guid.NewGuid().ToString("N")[..12], Name = "Reconciliation store " + Guid.NewGuid().ToString("N")[..8], Location = "Kanpur"
        });
        Assert.Equal(HttpStatusCode.Created, warehouseResponse.StatusCode);
        var warehouse = (await warehouseResponse.Content.ReadFromJsonAsync<WarehouseResponse>())!;
        async Task<T> Post<T>(string path, object request)
        {
            var result = await client.PostAsJsonAsync(path, request);
            Assert.Equal(HttpStatusCode.Created, result.StatusCode);
            return (await result.Content.ReadFromJsonAsync<T>())!;
        }
        async Task AssertInventory(decimal warehouseQty, decimal siteQty, decimal transitValue,
            decimal warehouseValue, decimal siteValue)
        {
            var rows = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
                $"/api/stock/balances?materialId={materialId}"))!.Items;
            Assert.Equal(warehouseQty, rows.Where(x => x.WarehouseId == warehouse.Id).Sum(x => x.Quantity));
            Assert.Equal(siteQty, rows.Where(x => x.SiteId == siteId).Sum(x => x.Quantity));
            Assert.Equal(warehouseQty + siteQty, rows.Sum(x => x.Quantity));
            Assert.Equal(warehouseValue, rows.Where(x => x.WarehouseId == warehouse.Id).Sum(x => x.Value));
            Assert.Equal(siteValue, rows.Where(x => x.SiteId == siteId).Sum(x => x.Value));
            var company = (await client.GetFromJsonAsync<CompanyInventoryValueResponse>(
                $"/api/stock/balances/company-value?materialId={materialId}"))!;
            Assert.Equal(warehouseValue, company.WarehouseStockValue);
            Assert.Equal(siteValue, company.SiteStockValue);
            Assert.Equal(transitValue, company.InTransitValue);
            Assert.Equal(warehouseValue + siteValue + transitValue, company.TotalInventoryValue);
            Assert.Equal(transitValue == 0 ? 0 : 1, company.PendingTransferCount);
            Assert.Equal(0m, company.ResolvedTransferLossValue);
        }

        var openingRequest = new OpeningStockVoucherRequest
        {
            WarehouseId = warehouse.Id, RequestId = Guid.NewGuid(),
            Lines = [new() { MaterialId = materialId, Quantity = 100, UnitCost = openingRate }]
        };
        var opening = await Post<OpeningStockVoucherResponse>("/api/opening-stock/vouchers", openingRequest);
        Assert.Equal(100m * openingRate, opening.Value);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/opening-stock/vouchers", openingRequest)).StatusCode);
        await AssertInventory(100, 0, 0, 100m * openingRate, 0);

        var draft = NewInvoice(supplierId, siteId, materials);
        draft.SiteId = null;
        draft.WarehouseId = warehouse.Id;
        draft.Lines = [new() { MaterialId = materialId, Quantity = 50, UnitPrice = purchaseRate }];
        var invoice = await Post<PurchaseInvoiceResponse>("/api/purchase-invoices", draft);
        await AssertInventory(100, 0, 0, 100m * openingRate, 0);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);
        // Both datasets have a weighted average acquisition cost of 350.
        await AssertInventory(150, 0, 0, 52500, 0);

        var dispatchRequest = new MaterialTransferRequest
        {
            RequestId = Guid.NewGuid(), FromWarehouseId = warehouse.Id, ToSiteId = siteId,
            MaterialId = materialId, Quantity = 40
        };
        var dispatch = await Post<MaterialTransferResponse>("/api/material-transfers", dispatchRequest);
        Assert.Equal(14000m, dispatch.Value);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/material-transfers", dispatchRequest)).StatusCode);
        await AssertInventory(110, 0, 14000, 38500, 0);
        var receivePath = $"/api/material-transfers/{dispatch.Id}/receive";
        var receive = new MaterialTransferReceiptRequest { RequestId = Guid.NewGuid(), Quantity = 30 };
        var partialResponse = await client.PostAsJsonAsync(receivePath, receive);
        partialResponse.EnsureSuccessStatusCode();
        var partial = (await partialResponse.Content.ReadFromJsonAsync<MaterialTransferResponse>())!;
        Assert.Equal(10m, partial.RemainingQuantity);
        Assert.Equal(3500m, partial.RemainingValue);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(receivePath, receive)).StatusCode);
        await AssertInventory(110, 30, 3500, 38500, 10500);
        receive.RequestId = Guid.NewGuid();
        receive.Quantity = 11;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(receivePath, receive)).StatusCode);
        await AssertInventory(110, 30, 3500, 38500, 10500);
        receive.Quantity = 10;
        var finalResponse = await client.PostAsJsonAsync(receivePath, receive);
        finalResponse.EnsureSuccessStatusCode();
        var received = (await finalResponse.Content.ReadFromJsonAsync<MaterialTransferResponse>())!;
        Assert.Equal(0m, received.RemainingQuantity);
        Assert.Equal(40m, received.Events.Sum(x => x.Quantity));
        Assert.Equal(14000m, received.Events.Sum(x => x.Value));
        await AssertInventory(110, 40, 0, 38500, 14000);

        var issue = new SiteMaterialIssueVoucherRequest
        {
            RequestId = Guid.NewGuid(), SiteId = siteId, WorkFront = "Foundation", IssuedTo = "Foreman",
            Lines = [new() { MaterialId = materialId, Quantity = 15 },
                new() { MaterialId = materials[1], Quantity = 1 }]
        };
        const string issuePath = "/api/site-material-issues/vouchers";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(issuePath, issue)).StatusCode);
        await AssertInventory(110, 40, 0, 38500, 14000);
        issue.Lines.RemoveAt(1);
        var issued = await Post<SiteMaterialIssueVoucherResponse>(issuePath, issue);
        Assert.Equal(5250m, issued.IssueCost);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(issuePath, issue)).StatusCode);
        await AssertInventory(110, 25, 0, 38500, 8750);

        var returnRequest = new PurchaseReturnVoucherRequest
        {
            RequestId = Guid.NewGuid(), PurchaseInvoiceId = invoice.Id, Reason = "Surplus",
            Lines = [new() { PurchaseInvoiceLineId = Assert.Single(invoice.Lines).Id, Quantity = 10 }]
        };
        const string returnPath = "/api/purchase-returns/vouchers";
        var returned = await Post<PurchaseReturnVoucherResponse>(returnPath, returnRequest);
        Assert.Equal(10m * purchaseRate, returned.Amount);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(returnPath, returnRequest)).StatusCode);
        // Stock uses the existing moving-average valuation after costed dispatch;
        // supplier credit uses the original invoice price.
        await AssertInventory(100, 25, 0, 35000, 8750);

        var adjustment = new StockAdjustmentVoucherRequest
        {
            SiteId = siteId, RequestId = Guid.NewGuid(), Reason = "Physical shortage",
            Lines = [new() { MaterialId = materialId, BookQuantity = 40, PhysicalQuantity = 20 }]
        };
        const string adjustmentPath = "/api/stock-adjustments/vouchers";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(adjustmentPath, adjustment)).StatusCode);
        await AssertInventory(100, 25, 0, 35000, 8750);
        adjustment.Lines[0].BookQuantity = 25;
        var adjusted = await Post<StockAdjustmentVoucherResponse>(adjustmentPath, adjustment);
        Assert.Equal(-5m, Assert.Single(adjusted.Lines).Difference);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(adjustmentPath, adjustment)).StatusCode);
        await AssertInventory(100, 20, 0, 35000, 7000);

        var sourceInvoice = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{invoice.Id}"))!;
        Assert.Equal(10m, Assert.Single(sourceInvoice.Lines).ReturnedQuantity);
        Assert.Equal(40m * purchaseRate, sourceInvoice.Outstanding);
        var ledger = (await client.GetFromJsonAsync<PagedResult<SupplierLedgerEntryResponse>>(
            $"/api/supplier-ledger?supplierId={supplierId}"))!;
        Assert.Equal(10m * purchaseRate, Assert.Single(ledger.Items.Where(x => x.Type == "Purchase Return")).Debit);
    }

    [Fact]
    public async Task LegacyPurchaseReturn_WithRequestId_ReplaysWithoutDuplicateSupplierCredit()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (supplierId, siteId, materials) = await CreateMasters(client);
        var draft = await client.PostAsJsonAsync("/api/purchase-invoices", NewInvoice(supplierId, siteId, materials));
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);
        var invoice = (await draft.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).EnsureSuccessStatusCode();
        var request = new PurchaseReturnRequest { RequestId = Guid.NewGuid(),
            PurchaseInvoiceLineId = invoice.Lines.Single(x => x.MaterialId == materials[0]).Id,
            Quantity = 2, Reason = "Surplus" };
        const string path = "/api/purchase-returns";
        var first = await client.PostAsJsonAsync(path, request);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var id = (await first.Content.ReadFromJsonAsync<PurchaseReturnResponse>())!.Id;
        var replay = await client.PostAsJsonAsync(path, request);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(id, (await replay.Content.ReadFromJsonAsync<PurchaseReturnResponse>())!.Id);
        request.Quantity = 3;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(path, request)).StatusCode);
        var saved = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{invoice.Id}"))!;
        Assert.Equal(2m, saved.Lines.Single(x => x.MaterialId == materials[0]).ReturnedQuantity);
        Assert.Equal(1200m, saved.Outstanding);
        var stock = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={materials[0]}"))!;
        Assert.Equal(8m, Assert.Single(stock.Items).Quantity);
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
                Code = $"PUR-SUP-{sequence}", Name = $"Cement Traders {sequence}",
                ContactName = "Sales", City = "Kanpur"
            });
        supplierResponse.EnsureSuccessStatusCode();
        var supplier = (await supplierResponse.Content.ReadFromJsonAsync<SupplierResponse>())!;

        var projectResponse = await client.PostAsJsonAsync("/api/projects",
            new ProjectRequest
            {
                Code = $"PUR-PRJ-{sequence}", Name = "Housing Construction",
                CustomerId = await ProjectClientTestData.CreateAsync(client, "Owner"), Location = "Kanpur",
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
                    Code = $"PUR-MAT-{sequence}-{i}", Name = $"Material {i} ({sequence})",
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
