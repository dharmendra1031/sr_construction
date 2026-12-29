using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class StockMovementsApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly ConstructionApiFactory _factory;

    public StockMovementsApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task SiteIssueAndAdjustmentUpdateBalanceWithoutChangingOpening()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        await PostOpening(client, siteId, materialId, 100);

        var issue = await client.PostAsJsonAsync("/api/site-material-issues",
            new SiteMaterialIssueRequest
            {
                SiteId = siteId, MaterialId = materialId, Quantity = 30,
                WorkFront = "Tower A - Floor 1", IssuedTo = "Foreman"
            });
        Assert.Equal(HttpStatusCode.Created, issue.StatusCode);
        var issued = await issue.Content.ReadFromJsonAsync<SiteMaterialIssueResponse>();
        Assert.NotNull(issued);
        Assert.True(issued.Id > 0);
        Assert.Equal(70m, issued.BalanceAfter);
        Assert.Equal(3000m, issued.IssueCost);

        var adjustment = await client.PostAsJsonAsync("/api/stock-adjustments",
            new StockAdjustmentRequest
            {
                SiteId = siteId, MaterialId = materialId, PhysicalQuantity = 60,
                Reason = "Verified damaged material"
            });
        Assert.Equal(HttpStatusCode.Created, adjustment.StatusCode);
        var adjusted = await adjustment.Content.ReadFromJsonAsync<StockAdjustmentResponse>();
        Assert.NotNull(adjusted);
        Assert.Equal(70m, adjusted.BookQuantity);
        Assert.Equal(60m, adjusted.PhysicalQuantity);
        Assert.Equal(-10m, adjusted.Difference);

        var opening = await client.GetFromJsonAsync<PagedResult<OpeningStockResponse>>(
            $"/api/opening-stock?siteId={siteId}");
        Assert.NotNull(opening);
        Assert.Equal(100m, Assert.Single(opening.Items).Quantity);

        var balance = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}");
        Assert.NotNull(balance);
        Assert.Equal(60m, Assert.Single(balance.Items).Quantity);
        Assert.Equal(6000m, balance.Items[0].Value);

        var issues = await client.GetFromJsonAsync<PagedResult<SiteMaterialIssueResponse>>(
            $"/api/site-material-issues?siteId={siteId}");
        Assert.NotNull(issues);
        Assert.Equal(issued.Id, Assert.Single(issues.Items).Id);

        var adjustments = await client.GetFromJsonAsync<PagedResult<StockAdjustmentResponse>>(
            $"/api/stock-adjustments?siteId={siteId}");
        Assert.NotNull(adjustments);
        Assert.Equal(adjusted.Id, Assert.Single(adjustments.Items).Id);
    }

    [Fact]
    public async Task IssueCannotUseMoreThanAvailableStock()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        await PostOpening(client, siteId, materialId, 10);

        var request = new SiteMaterialIssueRequest
        {
            SiteId = siteId, MaterialId = materialId, Quantity = 11,
            WorkFront = "Site Office", IssuedTo = "Supervisor"
        };
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/site-material-issues", request)).StatusCode);

        request.Quantity = 10;
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/site-material-issues", request)).StatusCode);

        request.Quantity = 1;
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/site-material-issues", request)).StatusCode);
    }

    [Fact]
    public async Task SiteIssueWorkFrontIsOptionalButRecipientRemainsRequired()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        await PostOpening(client, siteId, materialId, 10);
        var request = new SiteMaterialIssueVoucherRequest
        {
            SiteId = siteId, WorkFront = null, IssuedTo = "Foreman",
            RequestId = Guid.NewGuid(),
            Lines = [new SiteMaterialIssueLineRequest { MaterialId = materialId, Quantity = 2 }]
        };
        var response = await client.PostAsJsonAsync("/api/site-material-issues/vouchers", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var voucher = (await response.Content.ReadFromJsonAsync<SiteMaterialIssueVoucherResponse>())!;
        Assert.Equal("", voucher.WorkFront);
        Assert.Equal("Foreman", voucher.IssuedTo);
        Assert.Equal(8m, Assert.Single(voucher.Lines).BalanceAfter);
        request.IssuedTo = "";
        request.RequestId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/site-material-issues/vouchers", request)).StatusCode);
    }

    [Fact]
    public async Task MissingOpeningAndInvalidQuantitiesAreRejected()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);

        var issue = new SiteMaterialIssueRequest
        {
            SiteId = siteId, MaterialId = materialId, Quantity = 1,
            WorkFront = "Floor 1", IssuedTo = "Store Receiver"
        };
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/site-material-issues", issue)).StatusCode);

        var adjustment = new StockAdjustmentRequest
        {
            SiteId = siteId, MaterialId = materialId,
            PhysicalQuantity = 15, Reason = "Count correction"
        };
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/stock-adjustments", adjustment)).StatusCode);

        await PostOpening(client, siteId, materialId, 10);
        issue.Quantity = -1;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/site-material-issues", issue)).StatusCode);

        adjustment.PhysicalQuantity = -5;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/stock-adjustments", adjustment)).StatusCode);

        adjustment.PhysicalQuantity = 10;
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/stock-adjustments", adjustment)).StatusCode);

        adjustment.PhysicalQuantity = 0;
        adjustment.Reason = "   ";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/stock-adjustments", adjustment)).StatusCode);
    }

    [Fact]
    public async Task AdjustmentCanIncreaseStockAndIssueCanConsumeIncrease()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        await PostOpening(client, siteId, materialId, 5);
        var adjustment = await client.PostAsJsonAsync("/api/stock-adjustments",
            new StockAdjustmentRequest
            {
                SiteId = siteId, MaterialId = materialId,
                PhysicalQuantity = 8, Reason = "Count verified"
            });
        Assert.Equal(HttpStatusCode.Created, adjustment.StatusCode);
        var created = await adjustment.Content.ReadFromJsonAsync<StockAdjustmentResponse>();
        Assert.NotNull(created);
        Assert.Equal(3m, created.Difference);

        var issue = await client.PostAsJsonAsync("/api/site-material-issues",
            new SiteMaterialIssueRequest
            {
                SiteId = siteId, MaterialId = materialId,
                Quantity = 8, WorkFront = "North Block", IssuedTo = "Foreman"
            });
        Assert.Equal(HttpStatusCode.Created, issue.StatusCode);

        var position = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}");
        Assert.NotNull(position);
        Assert.Equal(0m, Assert.Single(position.Items).Quantity);
        Assert.Equal(0m, position.Items[0].Value);
    }

    [Fact]
    public async Task ViewerCannotPostButStoreKeeperCan()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(admin);
        await PostOpening(admin, siteId, materialId, 10);

        var issue = new SiteMaterialIssueRequest
        {
            SiteId = siteId, MaterialId = materialId,
            Quantity = 2, WorkFront = "Tower", IssuedTo = "Foreman"
        };
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/site-material-issues", issue)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/stock-adjustments",
                new StockAdjustmentRequest
                {
                    SiteId = siteId, MaterialId = materialId,
                    PhysicalQuantity = 9, Reason = "Verified"
                })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync("/api/site-material-issues")).StatusCode);

        using var store = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        Assert.Equal(HttpStatusCode.Created,
            (await store.PostAsJsonAsync("/api/site-material-issues", issue)).StatusCode);

        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/stock-adjustments")).StatusCode);
    }

    [Fact]
    public async Task InactiveMaterialAndSiteBlockNewPosting()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        await PostOpening(client, siteId, materialId, 10);
        var request = new StockAdjustmentRequest
        {
            SiteId = siteId, MaterialId = materialId,
            PhysicalQuantity = 5, Reason = "Recount"
        };

        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PatchAsJsonAsync($"/api/materials/{materialId}/status",
                new StatusRequest { IsActive = false })).StatusCode);
        Assert.True((await client.GetFromJsonAsync<MaterialResponse>($"/api/materials/{materialId}"))!.IsActive);
        var issue = new SiteMaterialIssueRequest
        {
            SiteId = siteId, MaterialId = materialId, Quantity = 10,
            WorkFront = "Completed work", IssuedTo = "Foreman"
        };
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/site-material-issues", issue)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PatchAsJsonAsync($"/api/materials/{materialId}/status",
                new StatusRequest { IsActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/stock-adjustments", request)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PatchAsJsonAsync($"/api/materials/{materialId}/status",
                new StatusRequest { IsActive = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PatchAsJsonAsync($"/api/sites/{siteId}/status",
                new StatusRequest { IsActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/stock-adjustments", request)).StatusCode);
    }

    [Fact]
    public async Task SiteCannotDeactivateUntilRemainingStockIsResolved()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        await PostOpening(client, siteId, materialId, 80);
        var status = new StatusRequest { IsActive = false };
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PatchAsJsonAsync($"/api/sites/{siteId}/status", status)).StatusCode);

        var site = await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}");
        Assert.NotNull(site);
        Assert.True(site.IsActive);

        var issue = new SiteMaterialIssueRequest
        {
            SiteId = siteId, MaterialId = materialId, Quantity = 80,
            WorkFront = "Completed work", IssuedTo = "Foreman"
        };
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/site-material-issues", issue)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await client.PatchAsJsonAsync($"/api/sites/{siteId}/status", status)).StatusCode);
        site = await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}");
        Assert.NotNull(site);
        Assert.False(site.IsActive);
    }

    [Fact]
    public async Task IssueVoucherPostsAllLinesOnceAndPreservesLegacyHistory()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, first) = await CreateMasters(client);
        var (_, second) = await CreateMasters(client);
        await PostOpening(client, siteId, first, 10);
        await PostOpening(client, siteId, second, 20);
        var legacy = await client.PostAsJsonAsync("/api/site-material-issues", new SiteMaterialIssueRequest
        {
            SiteId = siteId, MaterialId = first, Quantity = 1, WorkFront = "Old work", IssuedTo = "Foreman"
        });
        legacy.EnsureSuccessStatusCode();

        var request = new SiteMaterialIssueVoucherRequest
        {
            SiteId = siteId, WorkFront = "Floor 1", IssuedTo = "Foreman", RequestId = Guid.NewGuid(),
            Lines = [new() { MaterialId = first, Quantity = 2 }, new() { MaterialId = second, Quantity = 21 }]
        };
        var url = "/api/site-material-issues/vouchers";
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(url, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        var before = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>($"/api/stock/balances?siteId={siteId}");
        Assert.NotNull(before);
        Assert.Equal(9m, before.Items.Single(x => x.MaterialId == first).Quantity);
        Assert.Equal(20m, before.Items.Single(x => x.MaterialId == second).Quantity);
        request.Lines[1].MaterialId = first;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(url, request)).StatusCode);
        request.Lines[1].MaterialId = second;
        request.Lines[1].Quantity = 3;

        var response = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var voucher = await response.Content.ReadFromJsonAsync<SiteMaterialIssueVoucherResponse>();
        Assert.NotNull(voucher);
        Assert.Equal(2, voucher.Lines.Count);
        Assert.Equal(500m, voucher.IssueCost);
        var retry = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(voucher.Id, (await retry.Content.ReadFromJsonAsync<SiteMaterialIssueVoucherResponse>())!.Id);
        request.Lines[0].Quantity = 3;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        var after = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>($"/api/stock/balances?siteId={siteId}");
        Assert.NotNull(after);
        Assert.Equal(7m, after.Items.Single(x => x.MaterialId == first).Quantity);
        Assert.Equal(17m, after.Items.Single(x => x.MaterialId == second).Quantity);
        var history = await client.GetFromJsonAsync<PagedResult<SiteMaterialIssueVoucherResponse>>($"{url}?siteId={siteId}");
        Assert.NotNull(history);
        Assert.Equal(2, history.Total);
        Assert.Single(history.Items.Single(x => x.Id != voucher.Id).Lines);
        Assert.Equal(2, history.Items.Single(x => x.Id == voucher.Id).Lines.Count);
        var detail = await client.GetFromJsonAsync<SiteMaterialIssueVoucherResponse>($"{url}/{voucher.Id}");
        Assert.NotNull(detail);
        Assert.Equal(2, detail.Lines.Count);
        var summary = await client.GetFromJsonAsync<SiteIssueCostSummary>($"/api/site-material-issues/summary?siteId={siteId}");
        Assert.NotNull(summary);
        Assert.Equal(2, summary.VoucherCount);
        Assert.Equal(3, summary.ValuedIssueCount);
        Assert.Equal(600m, summary.PostedIssueCost);
    }

    [Fact]
    public async Task TransferRegisterGroupsBeforePagingAndFiltering()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (source, first) = await CreateMasters(client);
        var (destination, second) = await CreateMasters(client);
        await PostOpening(client, source, first, 10);
        await PostOpening(client, source, second, 20);
        var request = new MaterialTransferVoucherRequest
        {
            FromSiteId = source, ToSiteId = destination, RequestId = Guid.NewGuid(),
            Lines = [new() { MaterialId = first, Quantity = 2 }, new() { MaterialId = second, Quantity = 3 }]
        };
        var response = await client.PostAsJsonAsync("/api/material-transfers/vouchers", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var voucher = (await response.Content.ReadFromJsonAsync<MaterialTransferVoucherResponse>())!;
        var line = voucher.Lines.Single(x => x.MaterialId == first);
        var received = await client.PostAsJsonAsync($"/api/material-transfers/{line.Id}/receive",
            new MaterialTransferReceiptRequest { RequestId = Guid.NewGuid(), Quantity = 2 });
        received.EnsureSuccessStatusCode();

        var url = $"/api/material-transfers/register?materialId={first}";
        var pending = (await client.GetFromJsonAsync<PagedResult<MaterialTransferRegisterResponse>>(url + "&pending=true&pageSize=1"))!;
        var row = Assert.Single(pending.Items);
        Assert.Equal(1, pending.Total);
        Assert.Equal(voucher.Id, row.VoucherId);
        Assert.Equal(2, row.LineCount);
        Assert.Equal(1, row.PendingLineCount);
        Assert.Equal("PartiallyReceived", row.Status);
        Assert.Equal(500m, row.Value);
        Assert.Equal(300m, row.RemainingValue);
        Assert.Equal(200m, row.ReceivedValue);
        var sourceSite = (await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{source}"))!;
        var destinationSite = (await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{destination}"))!;
        foreach (var filter in new[] { $"search=MV-{voucher.Id:D6}", $"fromSiteId={source}&toSiteId={destination}",
            $"projectId={sourceSite.ProjectId}", $"projectId={destinationSite.ProjectId}" })
        {
            var filtered = (await client.GetFromJsonAsync<PagedResult<MaterialTransferRegisterResponse>>(
                url + "&" + filter + "&pending=true&pageSize=1"))!;
            Assert.Equal(1, filtered.Total);
            Assert.Equal(voucher.Id, Assert.Single(filtered.Items).VoucherId);
            Assert.Equal(2, filtered.Items[0].LineCount);
            Assert.Equal(500m, filtered.Items[0].Value);
        }
        foreach (var filter in new[] { $"fromSiteId={destination}", $"toSiteId={source}",
            $"projectId={int.MaxValue}", "search=NO-SUCH-TRANSFER" })
        {
            var excluded = (await client.GetFromJsonAsync<PagedResult<MaterialTransferRegisterResponse>>(url + "&" + filter))!;
            Assert.Empty(excluded.Items);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(url + $"&fromSiteId={source}&fromWarehouseId=1")).StatusCode);
        var closed = (await client.GetFromJsonAsync<PagedResult<MaterialTransferRegisterResponse>>(url + "&pending=false"))!;
        Assert.Empty(closed.Items);
        line = voucher.Lines.Single(x => x.MaterialId == second);
        received = await client.PostAsJsonAsync($"/api/material-transfers/{line.Id}/receive",
            new MaterialTransferReceiptRequest { RequestId = Guid.NewGuid(), Quantity = 3 });
        received.EnsureSuccessStatusCode();
        closed = (await client.GetFromJsonAsync<PagedResult<MaterialTransferRegisterResponse>>(url + "&pending=false"))!;
        Assert.Equal("Received", Assert.Single(closed.Items).Status);
        Assert.Equal(0m, closed.Items[0].RemainingValue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdjustmentVoucherPostsAtOneLocationAndRejectsStaleCounts(bool warehouseMode)
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, first) = await CreateMasters(client);
        var (_, second) = await CreateMasters(client);
        int? warehouseId = null;
        if (warehouseMode)
        {
            var response = await client.PostAsJsonAsync("/api/warehouses", new WarehouseRequest
            { Code = "ADJ-" + Guid.NewGuid().ToString("N")[..12], Name = "Adjustment store " + Guid.NewGuid().ToString("N")[..8], Location = "Kanpur" });
            response.EnsureSuccessStatusCode();
            warehouseId = (await response.Content.ReadFromJsonAsync<WarehouseResponse>())!.Id;
        }
        foreach (var materialId in new[] { first, second })
        {
            var opening = await client.PostAsJsonAsync("/api/opening-stock", new OpeningStockRequest
            { SiteId = warehouseMode ? null : siteId, WarehouseId = warehouseId, MaterialId = materialId, Quantity = 10, UnitCost = 100 });
            opening.EnsureSuccessStatusCode();
        }
        var filter = warehouseMode ? $"warehouseId={warehouseId}" : $"siteId={siteId}";
        var stockUrl = "/api/stock/balances?" + filter;
        var request = new StockAdjustmentVoucherRequest
        {
            SiteId = warehouseMode ? null : siteId, WarehouseId = warehouseId, RequestId = Guid.NewGuid(), Reason = "Physical count",
            Lines = [new() { MaterialId = first, BookQuantity = 10, PhysicalQuantity = 8 },
                new() { MaterialId = second, BookQuantity = 9, PhysicalQuantity = 12 }]
        };
        const string url = "/api/stock-adjustments/vouchers";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        var balances = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(stockUrl))!;
        Assert.All(balances.Items, x => Assert.Equal(10m, x.Quantity));
        request.Lines[1].BookQuantity = 10;
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(url, request)).StatusCode);
        var posted = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var voucher = (await posted.Content.ReadFromJsonAsync<StockAdjustmentVoucherResponse>())!;
        Assert.Equal(2, voucher.LineCount);
        Assert.Equal(-2m, voucher.Lines[0].Difference);
        Assert.Equal(2m, voucher.Lines[1].Difference);
        Assert.Equal(warehouseId, voucher.Lines[0].WarehouseId);
        var retry = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(voucher.Id, (await retry.Content.ReadFromJsonAsync<StockAdjustmentVoucherResponse>())!.Id);
        var register = (await client.GetFromJsonAsync<PagedResult<StockAdjustmentVoucherResponse>>($"{url}?{filter}&pageSize=1"))!;
        Assert.Equal(1, register.Total);
        Assert.Equal(2, Assert.Single(register.Items).LineCount);
        balances = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(stockUrl))!;
        Assert.Equal(8m, balances.Items.Single(x => x.MaterialId == first).Quantity);
        Assert.Equal(800m, balances.Items.Single(x => x.MaterialId == first).Value);
        Assert.Equal(12m, balances.Items.Single(x => x.MaterialId == second).Quantity);
        Assert.Equal(1200m, balances.Items.Single(x => x.MaterialId == second).Value);
        request.Lines[0].PhysicalQuantity = 7;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
    }

    [Fact]
    public async Task LegacyStockPosting_WithRequestId_ReplaysWithoutChangingStock()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        var opening = new OpeningStockRequest { SiteId = siteId, MaterialId = materialId,
            Quantity = 30, UnitCost = 100, RequestId = Guid.NewGuid() };
        const string openingPath = "/api/opening-stock";
        var opened = await client.PostAsJsonAsync(openingPath, opening);
        Assert.Equal(HttpStatusCode.Created, opened.StatusCode);
        var openingId = (await opened.Content.ReadFromJsonAsync<OpeningStockResponse>())!.Id;
        var openingReplay = await client.PostAsJsonAsync(openingPath, opening);
        Assert.Equal(HttpStatusCode.OK, openingReplay.StatusCode);
        Assert.Equal(openingId, (await openingReplay.Content.ReadFromJsonAsync<OpeningStockResponse>())!.Id);
        opening.Quantity = 31;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(openingPath, opening)).StatusCode);

        const string issuePath = "/api/site-material-issues";
        var issue = new SiteMaterialIssueRequest { SiteId = siteId, MaterialId = materialId,
            Quantity = 5, WorkFront = "Foundation", IssuedTo = "Foreman", RequestId = Guid.NewGuid() };
        var issued = await client.PostAsJsonAsync(issuePath, issue);
        Assert.Equal(HttpStatusCode.Created, issued.StatusCode);
        var issueId = (await issued.Content.ReadFromJsonAsync<SiteMaterialIssueResponse>())!.Id;
        var replay = await client.PostAsJsonAsync(issuePath, issue);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(issueId, (await replay.Content.ReadFromJsonAsync<SiteMaterialIssueResponse>())!.Id);
        issue.Quantity = 6;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(issuePath, issue)).StatusCode);
        issue.Quantity = 5;
        issue.RequestId = Guid.Empty;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(issuePath, issue)).StatusCode);

        const string adjustmentPath = "/api/stock-adjustments";
        var adjustment = new StockAdjustmentRequest { SiteId = siteId, MaterialId = materialId,
            PhysicalQuantity = 22, Reason = "Count", RequestId = Guid.NewGuid() };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(adjustmentPath, adjustment)).StatusCode);
        adjustment.BookQuantity = 30;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(adjustmentPath, adjustment)).StatusCode);
        adjustment.BookQuantity = 25;
        var adjusted = await client.PostAsJsonAsync(adjustmentPath, adjustment);
        Assert.Equal(HttpStatusCode.Created, adjusted.StatusCode);
        var adjustmentId = (await adjusted.Content.ReadFromJsonAsync<StockAdjustmentResponse>())!.Id;

        // A new issue is legitimate even when its business fields match an earlier one.
        issue.RequestId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(issuePath, issue)).StatusCode);
        var adjustmentReplay = await client.PostAsJsonAsync(adjustmentPath, adjustment);
        Assert.Equal(HttpStatusCode.OK, adjustmentReplay.StatusCode);
        Assert.Equal(adjustmentId, (await adjustmentReplay.Content.ReadFromJsonAsync<StockAdjustmentResponse>())!.Id);
        adjustment.PhysicalQuantity = 23;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(adjustmentPath, adjustment)).StatusCode);

        var balance = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={materialId}"))!;
        Assert.Equal(17m, Assert.Single(balance.Items).Quantity);
    }

    private static async Task<(int SiteId, int MaterialId)> CreateMasters(HttpClient client)
    {
        var id = Interlocked.Increment(ref _sequence);
        var projectResponse = await client.PostAsJsonAsync("/api/projects", new ProjectRequest
        {
            Code = $"MOV-PRJ-{id}", Name = "Construction Project",
            CustomerId = await ProjectClientTestData.CreateAsync(client, "Construction Client"), Location = "Kanpur",
            ManagerName = "Project Manager", ContractValue = 10000,
            ProgressPercentage = 0
        });
        projectResponse.EnsureSuccessStatusCode();
        var project = (await projectResponse.Content.ReadFromJsonAsync<ProjectResponse>())!;
        var siteResponse = await client.PostAsJsonAsync("/api/sites", new SiteRequest
        {
            ProjectId = project.Id, Code = $"MOV-SIT-{id}", Name = "Tower Site",
            Location = "Kanpur", SupervisorName = "Store Manager", WorkStage = "Foundation"
        });
        siteResponse.EnsureSuccessStatusCode();
        var site = (await siteResponse.Content.ReadFromJsonAsync<SiteResponse>())!;

        var materialResponse = await client.PostAsJsonAsync("/api/materials", new MaterialRequest
        {
            Code = $"MOV-MAT-{id}", Name = $"Cement {id}", Category = "Civil",
            Unit = "Bag", StandardRate = 100, ReorderLevel = 10
        });
        materialResponse.EnsureSuccessStatusCode();
        var material = (await materialResponse.Content.ReadFromJsonAsync<MaterialResponse>())!;
        return (site.Id, material.Id);
    }

    private static async Task PostOpening(HttpClient client, int siteId, int materialId,
        decimal quantity)
    {
        var response = await client.PostAsJsonAsync("/api/opening-stock",
            new OpeningStockRequest
            {
                SiteId = siteId, MaterialId = materialId,
                Quantity = quantity, UnitCost = 100
            });
        response.EnsureSuccessStatusCode();
    }
}
