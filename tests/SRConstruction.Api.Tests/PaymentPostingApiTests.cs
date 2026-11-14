using System.Net;
using System.Net.Http.Json;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class PaymentPostingApiTests : IClassFixture<ConstructionApiFactory>
{
    private static int _sequence;
    private readonly ConstructionApiFactory _factory;

    public PaymentPostingApiTests(ConstructionApiFactory factory)
    {
        _factory = factory;
        factory.Initialize();
    }

    [Fact]
    public async Task CustomerReceiptsReduceOpenBillAndIncreaseCashBalance()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (bill, customerId) = await IssueRaBill(client);
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 100));

        var request = new CustomerReceiptRequest
        {
            RaBillId = bill.Id, MoneyAccountId = account.Id,
            Reference = Reference("RCPT"), ReceiptDate = new DateOnly(2026, 11, 14),
            Amount = 400, Notes = "Customer installment"
        };
        var posted = await client.PostAsJsonAsync("/api/customer-receipts", request);
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var receipt = await posted.Content.ReadFromJsonAsync<CustomerReceiptResponse>();
        Assert.NotNull(receipt);
        Assert.True(receipt.Id > 0);
        Assert.Equal(customerId, receipt.CustomerId);
        Assert.Equal(account.Id, receipt.MoneyAccountId);

        var after = await client.GetFromJsonAsync<RaBillResponse>($"/api/ra-bills/{bill.Id}");
        Assert.NotNull(after);
        Assert.Equal(600m, after.OpenAmount);
        var cash = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{account.Id}");
        Assert.NotNull(cash);
        Assert.Equal(500m, cash.Balance);

        var ledger = await client.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>(
            $"/api/customer-ledger?customerId={customerId}");
        Assert.NotNull(ledger);
        Assert.Equal(2, ledger.Total);
        Assert.Equal("Customer Receipt", ledger.Items[1].Type);
        Assert.Equal(400m, ledger.Items[1].Credit);
        Assert.Equal(600m, ledger.Items[1].Balance);

        var list = await client.GetFromJsonAsync<PagedResult<CustomerReceiptResponse>>(
            $"/api/customer-receipts?customerId={customerId}&raBillId={bill.Id}");
        Assert.NotNull(list);
        Assert.Equal(receipt.Id, Assert.Single(list.Items).Id);

        request.Reference = request.Reference.ToLowerInvariant();
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/customer-receipts", request)).StatusCode);
        request.Reference = Reference("RCPT");
        request.Amount = 601;
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/customer-receipts", request)).StatusCode);

        var credit = await client.PostAsJsonAsync("/api/sales-credit-notes",
            new SalesCreditNoteRequest
            {
                RaBillId = bill.Id, CreditNumber = Reference("CREDIT"),
                CreditDate = new DateOnly(2026, 11, 14),
                Amount = 601, Reason = "Too much credit after receipt"
            });
        Assert.Equal(HttpStatusCode.Conflict, credit.StatusCode);

        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync("/api/customer-receipts", request)).StatusCode);
    }

    [Fact]
    public async Task SupplierAllocationDebitsAccountOnceWithoutChangingSupplierPayableAgain()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var payment = await RecordSupplierPayment(client);
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 500));

        var request = new SupplierPaymentAllocationRequest
        {
            PurchasePaymentId = payment.Id, MoneyAccountId = account.Id
        };
        var posted = await client.PostAsJsonAsync(
            "/api/supplier-payment-allocations", request);
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var allocation = await posted.Content.ReadFromJsonAsync<SupplierPaymentAllocationResponse>();
        Assert.NotNull(allocation);
        Assert.True(allocation.Id > 0);
        Assert.Equal(payment.Amount, allocation.Amount);
        Assert.Equal(payment.Id, allocation.PurchasePaymentId);

        var cash = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{account.Id}");
        Assert.NotNull(cash);
        Assert.Equal(500m - payment.Amount, cash.Balance);

        var invoice = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{payment.PurchaseInvoiceId}");
        Assert.NotNull(invoice);
        Assert.Equal(invoice.Amount - payment.Amount, invoice.Outstanding);

        var repeat = await client.PostAsJsonAsync(
            "/api/supplier-payment-allocations", request);
        Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
        var list = await client.GetFromJsonAsync<PagedResult<SupplierPaymentAllocationResponse>>(
            $"/api/supplier-payment-allocations?purchasePaymentId={payment.Id}");
        Assert.NotNull(list);
        Assert.Equal(allocation.Id, Assert.Single(list.Items).Id);

        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync(
                "/api/supplier-payment-allocations", request)).StatusCode);
    }

    [Fact]
    public async Task AllocationRejectsInsufficientFundsAndWrongAccountType()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var payment = await RecordSupplierPayment(client);
        var cash = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 10));
        var bank = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Bank, 1000));

        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/supplier-payment-allocations",
                new SupplierPaymentAllocationRequest
                {
                    PurchasePaymentId = payment.Id, MoneyAccountId = cash.Id
                })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/supplier-payment-allocations",
                new SupplierPaymentAllocationRequest
                {
                    PurchasePaymentId = payment.Id, MoneyAccountId = bank.Id
                })).StatusCode);

        var after = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cash.Id}");
        Assert.NotNull(after);
        Assert.Equal(10m, after.Balance);
    }

    private static async Task<(RaBillResponse Bill, int CustomerId)> IssueRaBill(
        HttpClient client)
    {
        var n = Interlocked.Increment(ref _sequence);
        var projectResponse = await client.PostAsJsonAsync("/api/projects",
            new ProjectRequest
            {
                Code = $"REC-PROJ-{n}", Name = "Receipt Project",
                ClientName = "Owner", Location = "Kanpur",
                ManagerName = "Engineer", ContractValue = 100000
            });
        projectResponse.EnsureSuccessStatusCode();
        var project = (await projectResponse.Content.ReadFromJsonAsync<ProjectResponse>())!;

        var customerResponse = await client.PostAsJsonAsync("/api/customers",
            new CustomerRequest
            {
                Code = $"REC-CUS-{n}", Name = "Customer",
                ContactName = "Accounts", Phone = "9000000000", City = "Kanpur"
            });
        customerResponse.EnsureSuccessStatusCode();
        var customer = (await customerResponse.Content.ReadFromJsonAsync<CustomerResponse>())!;

        var draftResponse = await client.PostAsJsonAsync("/api/ra-bills",
            new RaBillDraftRequest
            {
                ProjectId = project.Id, BillNumber = $"REC-RA-{n}",
                BillDate = new DateOnly(2026, 11, 14),
                PeriodStart = new DateOnly(2026, 11, 1),
                PeriodEnd = new DateOnly(2026, 11, 14),
                Lines = [new()
                {
                    Description = "Concrete", Unit = "m3", Quantity = 2, Rate = 500
                }]
            });
        draftResponse.EnsureSuccessStatusCode();
        var bill = (await draftResponse.Content.ReadFromJsonAsync<RaBillResponse>())!;
        var issueResponse = await client.PostAsJsonAsync(
            $"/api/ra-bills/{bill.Id}/issue",
            new RaBillIssueRequest { CustomerId = customer.Id, MeasurementVerified = true });
        issueResponse.EnsureSuccessStatusCode();
        return (bill, customer.Id);
    }

    private static async Task<PurchasePaymentResponse> RecordSupplierPayment(
        HttpClient client)
    {
        var n = Interlocked.Increment(ref _sequence);
        var supplierResponse = await client.PostAsJsonAsync("/api/suppliers",
            new SupplierRequest
            {
                Code = $"REC-SUP-{n}", Name = "Cement Vendor",
                ContactName = "Sales", Phone = "9000000000", City = "Kanpur"
            });
        supplierResponse.EnsureSuccessStatusCode();
        var supplier = (await supplierResponse.Content.ReadFromJsonAsync<SupplierResponse>())!;
        var projectResponse = await client.PostAsJsonAsync("/api/projects",
            new ProjectRequest
            {
                Code = $"REC-PRJ-{n}", Name = "Tower", ClientName = "Owner",
                Location = "Kanpur", ManagerName = "Engineer", ContractValue = 100000
            });
        projectResponse.EnsureSuccessStatusCode();
        var project = (await projectResponse.Content.ReadFromJsonAsync<ProjectResponse>())!;
        var siteResponse = await client.PostAsJsonAsync("/api/sites",
            new SiteRequest
            {
                ProjectId = project.Id, Code = $"REC-SITE-{n}",
                Name = "Work Site", Location = "Kanpur",
                SupervisorName = "Supervisor", WorkStage = "Foundation"
            });
        siteResponse.EnsureSuccessStatusCode();
        var site = (await siteResponse.Content.ReadFromJsonAsync<SiteResponse>())!;
        var materialResponse = await client.PostAsJsonAsync("/api/materials",
            new MaterialRequest
            {
                Code = $"REC-MAT-{n}", Name = "Cement",
                Category = "Civil", Unit = "Bag",
                StandardRate = 100, ReorderLevel = 2
            });
        materialResponse.EnsureSuccessStatusCode();
        var material = (await materialResponse.Content.ReadFromJsonAsync<MaterialResponse>())!;
        var invoiceResponse = await client.PostAsJsonAsync("/api/purchase-invoices",
            new PurchaseInvoiceDraftRequest
            {
                SupplierId = supplier.Id, SiteId = site.Id,
                InvoiceNumber = $"REC-INV-{n}",
                InvoiceDate = new DateOnly(2026, 11, 14),
                Lines = [new()
                {
                    MaterialId = material.Id, Quantity = 10, UnitPrice = 100
                }]
            });
        invoiceResponse.EnsureSuccessStatusCode();
        var invoice = (await invoiceResponse.Content.ReadFromJsonAsync<PurchaseInvoiceResponse>())!;
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsync(
                $"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);

        var paymentResponse = await client.PostAsJsonAsync("/api/purchase-payments",
            new PurchasePaymentRequest
            {
                PurchaseInvoiceId = invoice.Id, Amount = 200,
                PaymentDate = new DateOnly(2026, 11, 14),
                Method = "Cash", Reference = Reference("SUPPAY")
            });
        paymentResponse.EnsureSuccessStatusCode();
        return (await paymentResponse.Content.ReadFromJsonAsync<PurchasePaymentResponse>())!;
    }

    private static string Reference(string prefix) =>
        $"{prefix}-{Interlocked.Increment(ref _sequence):D6}";
}
