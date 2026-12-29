using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class OpeningStockApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly ConstructionApiFactory _factory;

    public OpeningStockApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task Posting_UsesNumericIdsAndComputesValue()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        var response = await client.PostAsJsonAsync("/api/opening-stock",
            new OpeningStockRequest
            {
                SiteId = siteId, MaterialId = materialId,
                Quantity = 12.500m, UnitCost = 410.25m
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var record = await response.Content.ReadFromJsonAsync<OpeningStockResponse>();
        Assert.NotNull(record);
        Assert.True(record.Id > 0);
        Assert.Equal(12.500m, record.Quantity);
        Assert.Equal(5128.13m, record.Value);
        Assert.True(record.PostedUtc <= DateTime.UtcNow);

        var balance = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}");
        Assert.NotNull(balance);
        Assert.Single(balance.Items);
        Assert.Equal(12.500m, balance.Items[0].Quantity);
        Assert.Equal(5128.13m, balance.Items[0].Value);

        var details = await client.GetFromJsonAsync<OpeningStockResponse>(
            $"/api/opening-stock/{record.Id}");
        Assert.NotNull(details);
        Assert.Equal(siteId, details.SiteId);
        Assert.Equal(materialId, details.MaterialId);
    }

    [Fact]
    public async Task OpeningStock_RejectsDuplicateButAllowsDifferentSites()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        var request = new OpeningStockRequest
        {
            SiteId = siteId, MaterialId = materialId,
            Quantity = 5, UnitCost = 100
        };

        var first = await client.PostAsJsonAsync("/api/opening-stock", request);
        var duplicate = await client.PostAsJsonAsync("/api/opening-stock", request);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var projectResponse = await client.GetFromJsonAsync<SiteResponse>(
            $"/api/sites/{siteId}");
        Assert.NotNull(projectResponse);
        var site = await CreateSite(client, projectResponse.ProjectId);
        request.SiteId = site.Id;
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(-1, 100)]
    [InlineData(1, -5)]
    [InlineData(1000001, 1)]
    public async Task Posting_RejectsInvalidQuantityOrUnitCost(
        int quantity, int unitCost)
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        var response = await client.PostAsJsonAsync("/api/opening-stock",
            new OpeningStockRequest
            {
                SiteId = siteId, MaterialId = materialId,
                Quantity = quantity, UnitCost = unitCost
            });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Posting_RejectsMissingOrInactiveReferences()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        var request = new OpeningStockRequest
        {
            SiteId = 99999999, MaterialId = materialId,
            Quantity = 1, UnitCost = 1
        };
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);

        request.SiteId = siteId;
        request.MaterialId = 99999999;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);

        request.MaterialId = materialId;
        await client.PatchAsJsonAsync($"/api/materials/{materialId}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);

        await client.PatchAsJsonAsync($"/api/materials/{materialId}/status",
            new StatusRequest { IsActive = true });
        await client.PatchAsJsonAsync($"/api/sites/{siteId}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);
    }

    [Fact]
    public async Task StoreKeeperCanPost_ViewerCannotPost()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(admin);
        var request = new OpeningStockRequest
        {
            SiteId = siteId, MaterialId = materialId,
            Quantity = 10, UnitCost = 100
        };

        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await viewer.GetAsync("/api/stock/balances")).StatusCode);

        using var store = _factory.CreateAuthenticatedClient(UserRoles.StoreKeeper);
        Assert.Equal(HttpStatusCode.Created,
            (await store.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);

        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/opening-stock")).StatusCode);
    }

    [Fact]
    public async Task Lists_FilterByNumericProjectAndSite()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/opening-stock", new OpeningStockRequest
            {
                SiteId = siteId, MaterialId = materialId,
                Quantity = 2, UnitCost = 50
            })).StatusCode);

        var site = await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}");
        Assert.NotNull(site);
        var list = await client.GetFromJsonAsync<PagedResult<OpeningStockResponse>>(
            $"/api/opening-stock?projectId={site.ProjectId}&siteId={siteId}&pageSize=5");
        Assert.NotNull(list);
        Assert.Single(list.Items);
        Assert.Equal(siteId, list.Items[0].SiteId);
        Assert.Equal(1, list.Total);

        var wrong = await client.GetFromJsonAsync<PagedResult<OpeningStockResponse>>(
            "/api/opening-stock?projectId=9999999");
        Assert.NotNull(wrong);
        Assert.Empty(wrong.Items);
    }


    [Fact]
    public async Task PostedOpeningLocksMaterialUnitAndSiteProject()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        var posted = await client.PostAsJsonAsync("/api/opening-stock",
            new OpeningStockRequest
            {
                SiteId = siteId, MaterialId = materialId,
                Quantity = 10, UnitCost = 100
            });
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);

        var material = await client.GetFromJsonAsync<MaterialResponse>(
            $"/api/materials/{materialId}");
        Assert.NotNull(material);
        var changeUnit = await client.PutAsJsonAsync($"/api/materials/{materialId}",
            new MaterialRequest
            {
                Code = material.Code, Name = material.Name,
                Category = material.Category, Unit = "MT",
                StandardRate = material.StandardRate,
                ReorderLevel = material.ReorderLevel
            });
        Assert.Equal(HttpStatusCode.Conflict, changeUnit.StatusCode);

        var site = await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}");
        Assert.NotNull(site);

        var newProject = await client.PostAsJsonAsync("/api/projects", new ProjectRequest
        {
            Code = $"MOVE-PRJ-{Interlocked.Increment(ref _sequence)}",
            Name = "New Project", CustomerId = await ProjectClientTestData.CreateAsync(client, "Client"),
            Location = "Kanpur", ManagerName = "Manager",
            ContractValue = 1000, ProgressPercentage = 0
        });
        newProject.EnsureSuccessStatusCode();
        var project = await newProject.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);

        var changeProject = await client.PutAsJsonAsync($"/api/sites/{siteId}",
            new SiteRequest
            {
                ProjectId = project.Id, Code = site.Code,
                Name = site.Name, Location = site.Location,
                SupervisorName = site.SupervisorName, WorkStage = site.WorkStage
            });
        Assert.Equal(HttpStatusCode.Conflict, changeProject.StatusCode);
    }

    [Fact]
    public async Task WarehouseOpeningUsesSameStockReportAndBlocksClosure()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        var created = await client.PostAsJsonAsync("/api/warehouses", new WarehouseRequest
        {
            Code = "WH-" + Guid.NewGuid().ToString("N")[..12],
            Name = "Main Godown " + Guid.NewGuid().ToString("N")[..8], Location = "Kanpur"
        });
        created.EnsureSuccessStatusCode();
        var warehouse = (await created.Content.ReadFromJsonAsync<WarehouseResponse>())!;
        var request = new OpeningStockRequest { WarehouseId = warehouse.Id, MaterialId = materialId,
            Quantity = 80, UnitCost = 350 };
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);
        request.SiteId = siteId;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);
        request.WarehouseId = null;
        request.Quantity = 20;
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/opening-stock", request)).StatusCode);
        var balances = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?materialId={materialId}"))!;
        Assert.Equal(2, balances.Total);
        var wh = Assert.Single(balances.Items, x => x.WarehouseId == warehouse.Id);
        Assert.Null(wh.SiteId);
        Assert.Equal(80m, wh.Quantity);
        Assert.Equal(28000m, wh.Value);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PatchAsJsonAsync($"/api/materials/{materialId}/status",
                new StatusRequest { IsActive = false })).StatusCode);
        Assert.Equal(20m, Assert.Single(balances.Items, x => x.SiteId == siteId).Quantity);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PatchAsJsonAsync($"/api/warehouses/{warehouse.Id}/status",
                new StatusRequest { IsActive = false })).StatusCode);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task TransferConservesStockAndValueAcrossPartialReceipts(bool fromWarehouse, bool toWarehouse)
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        var site = (await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}"))!;
        var secondSite = await CreateSite(client, site.ProjectId);
        async Task<int> CreateWarehouse()
        {
            var response = await client.PostAsJsonAsync("/api/warehouses", new WarehouseRequest
            {
                Code = "WH-" + Guid.NewGuid().ToString("N")[..12], Name = "Store " + Guid.NewGuid().ToString("N")[..8], Location = "Kanpur"
            });
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<WarehouseResponse>())!.Id;
        }
        var firstWarehouse = await CreateWarehouse();
        var secondWarehouse = await CreateWarehouse();
        var opening = new OpeningStockRequest
        {
            SiteId = fromWarehouse ? null : siteId, WarehouseId = fromWarehouse ? firstWarehouse : null,
            MaterialId = materialId, Quantity = 80, UnitCost = 350
        };
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/opening-stock", opening)).StatusCode);
        var request = new MaterialTransferRequest
        {
            RequestId = Guid.NewGuid(), FromSiteId = opening.SiteId, FromWarehouseId = opening.WarehouseId,
            ToSiteId = toWarehouse ? null : secondSite.Id, ToWarehouseId = toWarehouse ? secondWarehouse : null,
            MaterialId = materialId, Quantity = 50
        };
        var dispatch = await client.PostAsJsonAsync("/api/material-transfers", request);
        Assert.Equal(HttpStatusCode.Created, dispatch.StatusCode);
        var transfer = (await dispatch.Content.ReadFromJsonAsync<MaterialTransferResponse>())!;
        Assert.Equal(17500m, transfer.RemainingValue);
        Assert.Equal(50m, transfer.RemainingQuantity);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/material-transfers", request)).StatusCode);
        var fromFilter = fromWarehouse ? $"fromWarehouseId={firstWarehouse}" : $"fromSiteId={siteId}";
        var toFilter = toWarehouse ? $"toWarehouseId={secondWarehouse}" : $"toSiteId={secondSite.Id}";
        var registerUrl = $"/api/material-transfers/register?materialId={materialId}&{fromFilter}&{toFilter}&search=MT-{transfer.Id:D6}";
        var filtered = (await client.GetFromJsonAsync<PagedResult<MaterialTransferRegisterResponse>>(registerUrl))!;
        Assert.Equal(1, filtered.Total);
        Assert.Equal(transfer.Id, Assert.Single(filtered.Items).Id);
        var scoped = (await client.GetFromJsonAsync<PagedResult<MaterialTransferRegisterResponse>>(
            registerUrl + $"&projectId={site.ProjectId}"))!;
        Assert.Equal(fromWarehouse && toWarehouse ? 0 : 1, scoped.Total);
        var wrong = (await client.GetFromJsonAsync<PagedResult<MaterialTransferRegisterResponse>>(
            $"/api/material-transfers/register?materialId={materialId}&search=MV-{transfer.Id:D6}"))!;
        Assert.Empty(wrong.Items);

        async Task<decimal> Balance(int? sid, int? wid)
        {
            var filter = sid.HasValue ? $"siteId={sid}" : $"warehouseId={wid}";
            var result = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
                $"/api/stock/balances?{filter}&materialId={materialId}"))!;
            return result.Items.SingleOrDefault()?.Quantity ?? 0;
        }
        Assert.Equal(30m, await Balance(request.FromSiteId, request.FromWarehouseId));
        Assert.Equal(0m, await Balance(request.ToSiteId, request.ToWarehouseId));
        async Task<CompanyInventoryValueResponse> CompanyValue() =>
            (await client.GetFromJsonAsync<CompanyInventoryValueResponse>(
                $"/api/stock/balances/company-value?materialId={materialId}"))!;
        var company = await CompanyValue();
        Assert.Equal(17500m, company.InTransitValue);
        Assert.Equal(28000m, company.TotalInventoryValue);
        Assert.Equal(1, company.PendingTransferCount);
        var materialStatus = await client.PatchAsJsonAsync($"/api/materials/{materialId}/status",
            new StatusRequest { IsActive = false });
        Assert.Equal(HttpStatusCode.Conflict, materialStatus.StatusCode);
        Assert.Contains("pending transfers", await materialStatus.Content.ReadAsStringAsync());
        var target = toWarehouse ? $"/api/warehouses/{secondWarehouse}/status" : $"/api/sites/{secondSite.Id}/status";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(target, new StatusRequest { IsActive = false })).StatusCode);
        request.RequestId = Guid.NewGuid();
        request.Quantity = 31;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/material-transfers", request)).StatusCode);

        // Master permits case-only unit corrections after posting. Receiving
        // must not reject a valid transfer for the same unit.
        var material = (await client.GetFromJsonAsync<MaterialResponse>($"/api/materials/{materialId}"))!;
        var update = new MaterialRequest
        {
            Code = material.Code, Name = material.Name, Category = material.Category,
            Unit = "Kg", StandardRate = material.StandardRate, ReorderLevel = material.ReorderLevel
        };
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PutAsJsonAsync($"/api/materials/{materialId}", update)).StatusCode);
        update.Unit = "BAG";
        Assert.Equal(HttpStatusCode.OK,
            (await client.PutAsJsonAsync($"/api/materials/{materialId}", update)).StatusCode);
        var receipt = new MaterialTransferReceiptRequest { RequestId = Guid.NewGuid(), Quantity = 48 };
        var receive = await client.PostAsJsonAsync($"/api/material-transfers/{transfer.Id}/receive", receipt);
        receive.EnsureSuccessStatusCode();
        transfer = (await receive.Content.ReadFromJsonAsync<MaterialTransferResponse>())!;
        Assert.Equal(2m, transfer.RemainingQuantity);
        Assert.Equal(700m, transfer.RemainingValue);
        Assert.Equal(48m, await Balance(request.ToSiteId, request.ToWarehouseId));
        company = await CompanyValue();
        Assert.Equal(700m, company.InTransitValue);
        Assert.Equal(28000m, company.TotalInventoryValue);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/material-transfers/{transfer.Id}/receive", receipt)).StatusCode);
        receipt.RequestId = Guid.NewGuid();
        receipt.Quantity = 3;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/material-transfers/{transfer.Id}/receive", receipt)).StatusCode);
        receipt.Quantity = 2;
        receive = await client.PostAsJsonAsync($"/api/material-transfers/{transfer.Id}/receive", receipt);
        receive.EnsureSuccessStatusCode();
        transfer = (await receive.Content.ReadFromJsonAsync<MaterialTransferResponse>())!;
        Assert.Equal("Received", transfer.Status);
        Assert.Equal(0m, transfer.RemainingValue);
        Assert.Equal(50m, await Balance(request.ToSiteId, request.ToWarehouseId));
        var report = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>($"/api/stock/balances?materialId={materialId}"))!;
        Assert.Equal(80m, report.Items.Sum(x => x.Quantity));
        Assert.Equal(28000m, report.Items.Sum(x => x.Value));
        company = await CompanyValue();
        Assert.Equal(0m, company.InTransitValue);
        Assert.Equal(28000m, company.TotalInventoryValue);
        if (request.ToSiteId is int receivedSiteId)
        {
            var issued = await client.PostAsJsonAsync("/api/site-material-issues", new SiteMaterialIssueRequest
            {
                SiteId = receivedSiteId, MaterialId = materialId, Quantity = 5,
                WorkFront = "Foundation", IssuedTo = "Foreman"
            });
            Assert.Equal(HttpStatusCode.Created, issued.StatusCode);
            var issue = (await issued.Content.ReadFromJsonAsync<SiteMaterialIssueResponse>())!;
            Assert.Equal(1750m, issue.IssueCost);
            company = await CompanyValue();
            Assert.Equal(26250m, company.TotalInventoryValue);
            var costs = (await client.GetFromJsonAsync<SiteIssueCostSummary>(
                $"/api/site-material-issues/summary?siteId={receivedSiteId}"))!;
            Assert.Equal(1750m, costs.PostedIssueCost);
            Assert.Equal(1, costs.ValuedIssueCount);
        }
    }

    [Fact]
    public async Task MultiMaterialVoucherIsAtomicAndRetriedWithoutDuplicatePosting()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, cementId) = await CreateMasters(client);
        var (_, steelId) = await CreateMasters(client);
        var site = (await client.GetFromJsonAsync<SiteResponse>($"/api/sites/{siteId}"))!;
        var destination = await CreateSite(client, site.ProjectId);
        foreach (var materialId in new[] { cementId, steelId })
        {
            var opening = await client.PostAsJsonAsync("/api/opening-stock", new OpeningStockRequest
            {
                SiteId = siteId, MaterialId = materialId, Quantity = 20, UnitCost = 100
            });
            Assert.Equal(HttpStatusCode.Created, opening.StatusCode);
        }
        var request = new MaterialTransferVoucherRequest
        {
            RequestId = Guid.NewGuid(), FromSiteId = siteId, ToSiteId = destination.Id,
            Lines = [new() { MaterialId = cementId, Quantity = 5 }, new() { MaterialId = steelId, Quantity = 21 }]
        };
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/material-transfers/vouchers", request)).StatusCode);
        var balances = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>($"/api/stock/balances?siteId={siteId}"))!;
        Assert.Equal(40m, balances.Items.Sum(x => x.Quantity));
        request.Lines[1].Quantity = 10;
        var response = await client.PostAsJsonAsync("/api/material-transfers/vouchers", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var voucher = (await response.Content.ReadFromJsonAsync<MaterialTransferVoucherResponse>())!;
        Assert.Equal(2, voucher.Lines.Count);
        Assert.All(voucher.Lines, x => Assert.Equal(voucher.Id, x.VoucherId));
        Assert.Equal(1500m, voucher.Lines.Sum(x => x.RemainingValue));
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/material-transfers/vouchers", request)).StatusCode);
        balances = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>($"/api/stock/balances?siteId={siteId}"))!;
        Assert.Equal(25m, balances.Items.Sum(x => x.Quantity));
        var line = voucher.Lines.Single(x => x.MaterialId == cementId);
        var receipt = await client.PostAsJsonAsync($"/api/material-transfers/{line.Id}/receive",
            new MaterialTransferReceiptRequest { RequestId = Guid.NewGuid(), Quantity = 3 });
        receipt.EnsureSuccessStatusCode();
        voucher = (await client.GetFromJsonAsync<MaterialTransferVoucherResponse>($"/api/material-transfers/vouchers/{voucher.Id}"))!;
        Assert.Equal(2m, voucher.Lines.Single(x => x.MaterialId == cementId).RemainingQuantity);
        Assert.Equal(10m, voucher.Lines.Single(x => x.MaterialId == steelId).RemainingQuantity);
        var steel = voucher.Lines.Single(x => x.MaterialId == steelId);
        var batch = new MaterialTransferVoucherReceiptRequest
        {
            Lines = [
                new() { TransferId = line.Id, RequestId = Guid.NewGuid(), Quantity = 2 },
                new() { TransferId = steel.Id, RequestId = Guid.NewGuid(), Quantity = 11 }
            ]
        };
        var url = $"/api/material-transfers/vouchers/{voucher.Id}/receive";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, batch)).StatusCode);
        voucher = (await client.GetFromJsonAsync<MaterialTransferVoucherResponse>($"/api/material-transfers/vouchers/{voucher.Id}"))!;
        Assert.Equal(2m, voucher.Lines.Single(x => x.Id == line.Id).RemainingQuantity);
        Assert.Equal(10m, voucher.Lines.Single(x => x.Id == steel.Id).RemainingQuantity);
        batch.Lines[1].Quantity = 10;
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(url, batch)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(url, batch)).StatusCode);
        voucher = (await client.GetFromJsonAsync<MaterialTransferVoucherResponse>($"/api/material-transfers/vouchers/{voucher.Id}"))!;
        Assert.All(voucher.Lines, x => Assert.Equal(0m, x.RemainingQuantity));
        Assert.Equal(1500m, voucher.Lines.SelectMany(x => x.Events).Sum(x => x.Value));
        batch.Lines[0].Quantity = 1;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, batch)).StatusCode);
    }

    [Fact]
    public async Task StockReportRejectsOverflowingPaginationAndReturnsEmptyPage()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, materialId) = await CreateMasters(client);
        var url = $"/api/stock/balances?siteId={siteId}&materialId={materialId}";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync(url + "&page=2147483647&pageSize=100")).StatusCode);
        var empty = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(url))!;
        Assert.Empty(empty.Items);
        Assert.Equal(0, empty.Total);
        var opening = await client.PostAsJsonAsync("/api/opening-stock", new OpeningStockRequest
        {
            SiteId = siteId, MaterialId = materialId, Quantity = 10, UnitCost = 100
        });
        Assert.Equal(HttpStatusCode.Created, opening.StatusCode);
        var report = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(url))!;
        Assert.Equal(1000m, Assert.Single(report.Items).Value);
        Assert.Equal(1, report.Total);
        var beyond = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(url + "&page=2"))!;
        Assert.Empty(beyond.Items);
        Assert.Equal(1, beyond.Total);
    }

    [Fact]
    public async Task OpeningVoucherPostsAllMaterialsAndPagesByVoucher()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (siteId, first) = await CreateMasters(client);
        var (_, second) = await CreateMasters(client);
        var request = new OpeningStockVoucherRequest
        {
            SiteId = siteId, RequestId = Guid.NewGuid(),
            Lines = [new() { MaterialId = first, Quantity = 2, UnitCost = 100 },
                new() { MaterialId = int.MaxValue, Quantity = 3, UnitCost = 50 }]
        };
        const string url = "/api/opening-stock/vouchers";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(url, request)).StatusCode);
        var empty = (await client.GetFromJsonAsync<PagedResult<OpeningStockVoucherResponse>>($"{url}?siteId={siteId}"))!;
        Assert.Equal(0, empty.Total);
        request.Lines[1].MaterialId = second;
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(url, request)).StatusCode);
        var response = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var voucher = (await response.Content.ReadFromJsonAsync<OpeningStockVoucherResponse>())!;
        Assert.Equal(350m, voucher.Value);
        Assert.Equal(2, voucher.LineCount);
        var retry = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(voucher.Id, (await retry.Content.ReadFromJsonAsync<OpeningStockVoucherResponse>())!.Id);
        request.Lines[0].Quantity = 4;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        request.RequestId = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        var register = (await client.GetFromJsonAsync<PagedResult<OpeningStockVoucherResponse>>($"{url}?siteId={siteId}&pageSize=1"))!;
        Assert.Equal(1, register.Total);
        Assert.Equal(2, Assert.Single(register.Items).LineCount);
        var stock = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>($"/api/stock/balances?siteId={siteId}"))!;
        Assert.Equal(2m, stock.Items.Single(x => x.MaterialId == first).Quantity);
        Assert.Equal(3m, stock.Items.Single(x => x.MaterialId == second).Quantity);
    }

    private static async Task<(int SiteId, int MaterialId)> CreateMasters(HttpClient client)
    {
        var id = Interlocked.Increment(ref _sequence);
        var projectResponse = await client.PostAsJsonAsync("/api/projects", new ProjectRequest
        {
            Code = $"STK-PRJ-{id}", Name = "Warehouse Project",
            CustomerId = await ProjectClientTestData.CreateAsync(client, "Construction Client"), Location = "Kanpur",
            ManagerName = "Project Manager", ContractValue = 10000,
            ProgressPercentage = 0
        });
        projectResponse.EnsureSuccessStatusCode();
        var project = (await projectResponse.Content.ReadFromJsonAsync<ProjectResponse>())!;
        var site = await CreateSite(client, project.Id);

        var materialResponse = await client.PostAsJsonAsync("/api/materials", new MaterialRequest
        {
            Code = $"STK-MAT-{id}", Name = $"Cement {id}", Category = "Civil",
            Unit = "Bag", StandardRate = 420, ReorderLevel = 10
        });
        materialResponse.EnsureSuccessStatusCode();
        var material = (await materialResponse.Content.ReadFromJsonAsync<MaterialResponse>())!;
        return (site.Id, material.Id);
    }

    private static async Task<SiteResponse> CreateSite(HttpClient client, int projectId)
    {
        var id = Interlocked.Increment(ref _sequence);
        var response = await client.PostAsJsonAsync("/api/sites", new SiteRequest
        {
            ProjectId = projectId, Code = $"STK-SIT-{id}",
            Name = "Material Yard " + Guid.NewGuid().ToString("N")[..8], Location = "Kanpur",
            SupervisorName = "Store Supervisor", WorkStage = "Foundation"
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SiteResponse>())!;
    }
}
