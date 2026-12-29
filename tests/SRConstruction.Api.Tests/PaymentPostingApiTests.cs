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
    public async Task FinancialClosureRequiresSettlementAndAuditsAdminReopening()
    {
        using var admin = _factory.CreateAuthenticatedClient();
        using var manager = _factory.CreateAuthenticatedClient(UserRoles.ProjectManager);
        var (bill, _) = await IssueRaBill(admin);
        var url = $"/api/projects/{bill.ProjectId}";
        var reason = new ProjectFinancialTransitionRequest { Reason = "Accounts settled" };
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync(url + "/financial-close", reason)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(url + "/financial-close", reason)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PatchAsJsonAsync(url + "/status", new StatusRequest { IsActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(url + "/financial-close", reason)).StatusCode);
        var account = await MoneyAccountApiTests.Create(admin,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 100));
        var posted = await admin.PostAsJsonAsync("/api/customer-receipts", new CustomerReceiptRequest
        {
            RaBillId = bill.Id, MoneyAccountId = account.Id, Amount = 1000,
            Reference = Reference("FINAL-REC"), ReceiptDate = new DateOnly(2026, 11, 14)
        });
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var receipt = (await posted.Content.ReadFromJsonAsync<CustomerReceiptResponse>())!;
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync(url + "/financial-close", reason)).StatusCode);
        Assert.NotNull((await admin.GetFromJsonAsync<ProjectResponse>(url))!.FinanciallyClosedUtc);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(url + "/financial-close", reason)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PatchAsJsonAsync(url + "/status", new StatusRequest { IsActive = true })).StatusCode);
        var reversal = new CustomerReceiptReversalRequest { ReversalDate = new DateOnly(2026, 11, 15), Reason = "Correct receipt" };
        var reversalUrl = $"/api/customer-receipt-reversals/receipt/{receipt.Id}";
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(reversalUrl, reversal)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync(url + "/financial-reopen", reason)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(url + "/financial-reopen", new ProjectFinancialTransitionRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync(url + "/financial-reopen",
            new ProjectFinancialTransitionRequest { Reason = "Correct receipt" })).StatusCode);
        var project = (await admin.GetFromJsonAsync<ProjectResponse>(url))!;
        Assert.Null(project.FinanciallyClosedUtc);
        Assert.False(project.IsActive);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(reversalUrl, reversal)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(url + "/financial-close", reason)).StatusCode);
        var history = (await admin.GetFromJsonAsync<List<ProjectFinancialEventResponse>>(url + "/financial-history"))!;
        Assert.Equal(2, history.Count);
        Assert.Equal("Reopened", history[0].Action);
        Assert.Equal("Correct receipt", history[0].Reason);
        Assert.Equal("Closed", history[1].Action);
        Assert.All(history, x => Assert.True(x.PerformedByUserId > 0));
    }

    [Fact]
    public async Task ClosingCheckUsesOnlySelectedProjectAndRequiresSettlement()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (bill, customerId) = await IssueRaBill(client);
        var (otherBill, _) = await IssueRaBill(client, customerId);
        var url = $"/api/projects/{bill.ProjectId}/closing-check";
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync(
            $"/api/projects/{bill.ProjectId}/status", new StatusRequest { IsActive = false })).StatusCode);
        var before = (await client.GetFromJsonAsync<ProjectClosingCheckResponse>(url))!;
        Assert.True(before.IsOperationallyCompleted);
        Assert.False(before.CanClose);
        Assert.Equal(1000m, before.ClientOutstanding);
        Assert.Equal(1, before.UnsettledRaBillCount);
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 100));
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/customer-receipts",
            new CustomerReceiptRequest
            {
                RaBillId = bill.Id, MoneyAccountId = account.Id, Amount = 1000,
                Reference = Reference("CLOSE-RCPT"), ReceiptDate = new DateOnly(2026, 11, 14)
            })).StatusCode);
        var after = (await client.GetFromJsonAsync<ProjectClosingCheckResponse>(url))!;
        Assert.True(after.CanClose);
        Assert.Equal(0m, after.ClientOutstanding);
        Assert.Empty(after.Blockers);
        var other = (await client.GetFromJsonAsync<ProjectClosingCheckResponse>(
            $"/api/projects/{otherBill.ProjectId}/closing-check"))!;
        Assert.Equal(1000m, other.ClientOutstanding);
        Assert.False(other.CanClose);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task ClosingCheckSeparatesSupplierPayableFromPendingFunding()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var payment = await RecordSupplierPayment(client);
        await RecordSupplierPayment(client, payment.SupplierId);
        var invoice = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{payment.PurchaseInvoiceId}"))!;
        var url = $"/api/projects/{invoice.ProjectId}/closing-check";
        var before = (await client.GetFromJsonAsync<ProjectClosingCheckResponse>(url))!;
        Assert.False(before.CanClose);
        Assert.Equal(1, before.ActiveSiteCount);
        Assert.Equal(1, before.SiteStockOrTransitCount);
        Assert.Equal(800m, before.SupplierOutstanding);
        Assert.Equal(200m, before.UnfundedPaymentAmount);
        Assert.Equal(1, before.UnfundedPaymentCount);
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 500));
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/supplier-payment-allocations",
            new SupplierPaymentAllocationRequest { PurchasePaymentId = payment.Id, MoneyAccountId = account.Id })).StatusCode);
        var after = (await client.GetFromJsonAsync<ProjectClosingCheckResponse>(url))!;
        Assert.Equal(800m, after.SupplierOutstanding);
        Assert.Equal(0m, after.UnfundedPaymentAmount);
        Assert.False(after.CanClose);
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


    [Fact]
    public async Task OutstandingReportMatchesCustomerAndSupplierPostedBalances()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (bill, customerId) = await IssueRaBill(client);
        var payment = await RecordSupplierPayment(client);
        var customer = await client.GetFromJsonAsync<CustomerResponse>(
            $"/api/customers/{customerId}");
        var supplier = await client.GetFromJsonAsync<SupplierResponse>(
            $"/api/suppliers/{payment.SupplierId}");
        Assert.NotNull(customer);
        Assert.NotNull(supplier);

        var customerUrl = $"/api/outstanding-report?type=Customer&search={customer.Code}";
        var supplierUrl = $"/api/outstanding-report?type=Supplier&search={supplier.Code}";

        var initialCustomer = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            customerUrl);
        var initialSupplier = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            supplierUrl);
        Assert.NotNull(initialCustomer);
        Assert.NotNull(initialSupplier);

        var customerRow = Assert.Single(initialCustomer.Items);
        Assert.Equal(customerId, customerRow.PartyId);
        Assert.Equal("Customer", customerRow.Type);
        Assert.Equal(1000m, customerRow.Billed);
        Assert.Equal(0m, customerRow.Adjustments);
        Assert.Equal(0m, customerRow.Paid);
        Assert.Equal(1000m, customerRow.Outstanding);
        Assert.Equal(1, customerRow.OpenDocuments);
        Assert.NotNull(customerRow.LastActivity);

        var supplierRow = Assert.Single(initialSupplier.Items);
        Assert.Equal(payment.SupplierId, supplierRow.PartyId);
        Assert.Equal("Supplier", supplierRow.Type);
        Assert.Equal(1000m, supplierRow.Billed);
        Assert.Equal(200m, supplierRow.Paid);
        Assert.Equal(800m, supplierRow.Outstanding);

        var cash = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 500));
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/customer-receipts",
                new CustomerReceiptRequest
                {
                    RaBillId = bill.Id, MoneyAccountId = cash.Id,
                    Reference = Reference("OUT-RCPT"),
                    ReceiptDate = new DateOnly(2026, 11, 14),
                    Amount = 250
                })).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/sales-credit-notes",
                new SalesCreditNoteRequest
                {
                    RaBillId = bill.Id, CreditNumber = Reference("OUT-CREDIT"),
                    CreditDate = new DateOnly(2026, 11, 14),
                    Amount = 150, Reason = "Measurement correction"
                })).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/supplier-payment-allocations",
                new SupplierPaymentAllocationRequest
                {
                    PurchasePaymentId = payment.Id, MoneyAccountId = cash.Id
                })).StatusCode);

        var invoice = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{payment.PurchaseInvoiceId}");
        Assert.NotNull(invoice);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/purchase-returns",
                new PurchaseReturnRequest
                {
                    PurchaseInvoiceLineId = Assert.Single(invoice.Lines).Id,
                    Quantity = 2, Reason = "Returned unused material"
                })).StatusCode);

        var updatedCustomer = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            customerUrl);
        var updatedSupplier = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            supplierUrl);
        Assert.NotNull(updatedCustomer);
        Assert.NotNull(updatedSupplier);

        var customerAfter = Assert.Single(updatedCustomer.Items);
        Assert.Equal(1000m, customerAfter.Billed);
        Assert.Equal(150m, customerAfter.Adjustments);
        Assert.Equal(250m, customerAfter.Paid);
        Assert.Equal(600m, customerAfter.Outstanding);
        Assert.Equal(1, customerAfter.OpenDocuments);

        var supplierAfter = Assert.Single(updatedSupplier.Items);
        Assert.Equal(1000m, supplierAfter.Billed);
        Assert.Equal(200m, supplierAfter.Adjustments);
        Assert.Equal(200m, supplierAfter.Paid);
        Assert.Equal(600m, supplierAfter.Outstanding);
        Assert.Equal(1, supplierAfter.OpenDocuments);

        var supplierOutstanding = await client.GetFromJsonAsync<
            PagedResult<SupplierOutstandingResponse>>(
            $"/api/supplier-outstanding?search={supplier.Code}");
        Assert.NotNull(supplierOutstanding);
        Assert.Equal(supplierAfter.Outstanding,
            Assert.Single(supplierOutstanding.Items).Outstanding);

        var customerLedger = await client.GetFromJsonAsync<
            PagedResult<CustomerLedgerEntryResponse>>(
            $"/api/customer-ledger?customerId={customerId}");
        Assert.NotNull(customerLedger);
        Assert.Equal(customerAfter.Outstanding, customerLedger.Items.Last().Balance);
    }

    [Fact]
    public async Task OutstandingReportValidatesFiltersAndPaginatesAcrossPartyTypes()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (bill, customerId) = await IssueRaBill(client);
        var payment = await RecordSupplierPayment(client);
        var customer = await client.GetFromJsonAsync<CustomerResponse>(
            $"/api/customers/{customerId}");
        Assert.NotNull(customer);

        var customers = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            "/api/outstanding-report?type=Customer");
        var suppliers = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            "/api/outstanding-report?type=Supplier");
        var all = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            "/api/outstanding-report?type=All");
        Assert.NotNull(customers);
        Assert.NotNull(suppliers);
        Assert.NotNull(all);
        Assert.Equal(customers.Total + suppliers.Total, all.Total);

        var boundary = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            $"/api/outstanding-report?page=2&pageSize={customers.Total}");
        Assert.NotNull(boundary);
        Assert.Equal("Supplier", Assert.Single(boundary.Items.Take(1)).Type);
        Assert.Equal(payment.SupplierId,
            Assert.Single(suppliers.Items, x => x.PartyId == payment.SupplierId).PartyId);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/outstanding-report?type=Other")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/outstanding-report?pageSize=101")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/outstanding-report?page=0")).StatusCode);

        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/outstanding-report")).StatusCode);
    }


    [Fact]
    public async Task ReversalRestoresReceivableAndCorrectsCashWithoutDeletingReceipt()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (bill, customerId) = await IssueRaBill(client);
        var cash = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 100));
        var receipt = await client.PostAsJsonAsync("/api/customer-receipts",
            new CustomerReceiptRequest
            {
                RaBillId = bill.Id, MoneyAccountId = cash.Id,
                Reference = Reference("REV-COLLECT"),
                ReceiptDate = new DateOnly(2026, 11, 14),
                Amount = 400
            });
        receipt.EnsureSuccessStatusCode();
        var recorded = await receipt.Content.ReadFromJsonAsync<CustomerReceiptResponse>();
        Assert.NotNull(recorded);
        Assert.False(recorded.IsReversed);

        var request = new CustomerReceiptReversalRequest
        {
            ReversalDate = new DateOnly(2026, 11, 15),
            Reason = "Duplicate receipt entered"
        };
        var response = await client.PostAsJsonAsync(
            $"/api/customer-receipt-reversals/receipt/{recorded.Id}", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reversal = await response.Content.ReadFromJsonAsync<CustomerReceiptReversalResponse>();
        Assert.NotNull(reversal);
        Assert.True(reversal.Id > 0);
        Assert.Equal(recorded.Id, reversal.CustomerReceiptId);
        Assert.Equal(400m, reversal.Amount);
        Assert.Equal(request.Reason, reversal.Reason);

        var savedReceipt = await client.GetFromJsonAsync<CustomerReceiptResponse>(
            $"/api/customer-receipts/{recorded.Id}");
        Assert.NotNull(savedReceipt);
        Assert.True(savedReceipt.IsReversed);
        Assert.Equal(request.ReversalDate, savedReceipt.ReversalDate);
        Assert.Equal(request.Reason, savedReceipt.ReversalReason);

        var account = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cash.Id}");
        Assert.NotNull(account);
        Assert.Equal(100m, account.Balance);
        var issued = await client.GetFromJsonAsync<RaBillResponse>(
            $"/api/ra-bills/{bill.Id}");
        Assert.NotNull(issued);
        Assert.Equal(1000m, issued.OpenAmount);

        var customerLedger = await client.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>(
            $"/api/customer-ledger?customerId={customerId}");
        Assert.NotNull(customerLedger);
        Assert.Equal(3, customerLedger.Total);
        Assert.Equal("Receipt Reversal", customerLedger.Items[2].Type);
        Assert.Equal(400m, customerLedger.Items[2].Debit);
        Assert.Equal(1000m, customerLedger.Items[2].Balance);

        var outstanding = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            "/api/outstanding-report?type=Customer");
        Assert.NotNull(outstanding);
        Assert.Equal(1000m, outstanding.Items.Single(x => x.PartyId == customerId).Outstanding);
        var dayBook = await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>(
            $"/api/day-book?moneyAccountId={cash.Id}");
        Assert.NotNull(dayBook);
        Assert.Equal(2, dayBook.Total);
        Assert.Equal(400m, dayBook.Items.Sum(x => x.Debit));
        Assert.Equal(400m, dayBook.Items.Sum(x => x.Credit));
        Assert.Contains(dayBook.Items, x => x.Type == "Receipt Reversal");

        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(
                $"/api/customer-receipt-reversals/receipt/{recorded.Id}", request))
                .StatusCode);
        var audit = await client.GetFromJsonAsync<CustomerReceiptReversalResponse>(
            $"/api/customer-receipt-reversals/{reversal.Id}");
        Assert.NotNull(audit);
        Assert.Equal(reversal.Id, audit.Id);
    }

    [Fact]
    public async Task ReceiptReversalCannotOverdrawCashOrBypassAdminPermissions()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (bill, _) = await IssueRaBill(client);
        var cash = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 10));
        var bank = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Bank, 0));
        var recorded = await client.PostAsJsonAsync("/api/customer-receipts",
            new CustomerReceiptRequest
            {
                RaBillId = bill.Id, MoneyAccountId = cash.Id,
                Reference = Reference("REV-TEST"), ReceiptDate = new DateOnly(2026, 11, 14),
                Amount = 400
            });
        recorded.EnsureSuccessStatusCode();
        var receipt = await recorded.Content.ReadFromJsonAsync<CustomerReceiptResponse>();
        Assert.NotNull(receipt);

        var url = $"/api/customer-receipt-reversals/receipt/{receipt.Id}";
        var reversal = new CustomerReceiptReversalRequest
        {
            ReversalDate = new DateOnly(2026, 11, 14),
            Reason = "Erroneous receipt"
        };
        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsJsonAsync(url, reversal)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await viewer.PostAsJsonAsync(url, reversal)).StatusCode);
        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync(url, reversal)).StatusCode);

        reversal.ReversalDate = new DateOnly(2026, 11, 13);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(url, reversal)).StatusCode);
        reversal.ReversalDate = new DateOnly(2026, 11, 14);
        reversal.Reason = " ";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url, reversal)).StatusCode);
        reversal.Reason = "Erroneous receipt";

        var transfer = MoneyAccountApiTests.NewTransfer(cash.Id, bank.Id, 100);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/money-transfers", transfer)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(url, reversal)).StatusCode);

        var before = await client.GetFromJsonAsync<RaBillResponse>(
            $"/api/ra-bills/{bill.Id}");
        Assert.NotNull(before);
        Assert.Equal(600m, before.OpenAmount);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/money-transfers",
                MoneyAccountApiTests.NewTransfer(bank.Id, cash.Id, 100))).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync(url, reversal)).StatusCode);
        var after = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cash.Id}");
        Assert.NotNull(after);
        Assert.Equal(10m, after.Balance);
    }

    [Fact]
    public async Task UnallocatedSupplierReversalRestoresPayableWithoutChangingCash()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var payment = await RecordSupplierPayment(client);
        var cash = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 500));
        var url = $"/api/supplier-payment-reversals/payment/{payment.Id}";
        var correction = new SupplierPaymentReversalRequest
        {
            ReversalDate = new DateOnly(2026, 11, 15),
            Reason = "Wrong supplier payment entered"
        };

        using var accountant = _factory.CreateAuthenticatedClient(UserRoles.Accountant);
        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await accountant.PostAsJsonAsync(url, correction)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync(url, correction)).StatusCode);
        correction.ReversalDate = new DateOnly(2026, 11, 13);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(url, correction)).StatusCode);
        correction.ReversalDate = new DateOnly(2026, 11, 15);
        correction.Reason = " ";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url, correction)).StatusCode);
        correction.Reason = "Wrong supplier payment entered";

        var response = await client.PostAsJsonAsync(url, correction);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reversal = await response.Content.ReadFromJsonAsync<SupplierPaymentReversalResponse>();
        Assert.NotNull(reversal);
        Assert.True(reversal.Id > 0);
        Assert.Null(reversal.MoneyAccountId);
        Assert.False(reversal.FundsRestoredConfirmed);

        var invoice = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{payment.PurchaseInvoiceId}");
        Assert.Equal(1000m, invoice!.Outstanding);
        var ledger = await client.GetFromJsonAsync<PagedResult<SupplierLedgerEntryResponse>>(
            $"/api/supplier-ledger?supplierId={payment.SupplierId}");
        Assert.NotNull(ledger);
        Assert.Equal(3, ledger.Total);
        Assert.Equal("Supplier Payment Reversal", ledger.Items[^1].Type);
        Assert.Equal(1000m, ledger.Items[^1].Balance);
        Assert.Equal(500m, (await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cash.Id}"))!.Balance);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/supplier-payment-allocations",
                new SupplierPaymentAllocationRequest
                {
                    PurchasePaymentId = payment.Id, MoneyAccountId = cash.Id
                })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(url, correction)).StatusCode);
        var saved = await client.GetFromJsonAsync<PurchasePaymentResponse>(
            $"/api/purchase-payments/{payment.Id}");
        Assert.True(saved!.IsReversed);
        Assert.Equal(correction.Reason, saved.ReversalReason);
    }

    [Fact]
    public async Task FundedSupplierReversalRequiresConfirmationAndReconcilesBalances()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var payment = await RecordSupplierPayment(client);
        var cash = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 500));
        var allocation = await client.PostAsJsonAsync("/api/supplier-payment-allocations",
            new SupplierPaymentAllocationRequest
            {
                PurchasePaymentId = payment.Id, MoneyAccountId = cash.Id
            });
        Assert.Equal(HttpStatusCode.Created, allocation.StatusCode);
        Assert.Equal(300m, (await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cash.Id}"))!.Balance);

        var url = $"/api/supplier-payment-reversals/payment/{payment.Id}";
        var correction = new SupplierPaymentReversalRequest
        {
            ReversalDate = new DateOnly(2026, 11, 15),
            Reason = "Funding was incorrectly recorded"
        };
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(url, correction)).StatusCode);
        correction.FundsRestoredConfirmed = true;

        var response = await client.PostAsJsonAsync(url, correction);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reversal = await response.Content.ReadFromJsonAsync<SupplierPaymentReversalResponse>();
        Assert.NotNull(reversal);
        Assert.Equal(cash.Id, reversal.MoneyAccountId);
        Assert.True(reversal.FundsRestoredConfirmed);
        Assert.Equal(500m, (await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cash.Id}"))!.Balance);

        var payable = await client.GetFromJsonAsync<PagedResult<SupplierOutstandingResponse>>(
            "/api/supplier-outstanding");
        Assert.Equal(1000m, payable!.Items.Single(x =>
            x.SupplierId == payment.SupplierId).Outstanding);
        var outstanding = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            "/api/outstanding-report?type=Supplier");
        Assert.Equal(1000m, outstanding!.Items.Single(x =>
            x.PartyId == payment.SupplierId).Outstanding);

        var dayBook = await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>(
            $"/api/day-book?moneyAccountId={cash.Id}");
        Assert.NotNull(dayBook);
        Assert.Equal(2, dayBook.Total);
        Assert.Equal(200m, dayBook.Items.Sum(x => x.Debit));
        Assert.Equal(200m, dayBook.Items.Sum(x => x.Credit));
        Assert.Contains(dayBook.Items, x => x.Type == "Supplier Payment Reversal");

        var audit = await client.GetFromJsonAsync<SupplierPaymentReversalResponse>(
            $"/api/supplier-payment-reversals/{reversal.Id}");
        Assert.Equal(reversal.Id, audit!.Id);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(url, correction)).StatusCode);
    }

    [Fact]
    public async Task ReceiptVoucherAllocatesAndReversesAllBillsAtomically()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var (first, customerId) = await IssueRaBill(client);
        var (second, _) = await IssueRaBill(client, customerId);
        var (foreign, _) = await IssueRaBill(client);
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 100));
        var request = new CustomerReceiptVoucherRequest
        {
            MoneyAccountId = account.Id, Reference = Reference("VOUCHER"), ReceiptDate = new DateOnly(2026, 11, 14),
            Lines = [new() { RaBillId = first.Id, Amount = 300 }, new() { RaBillId = second.Id, Amount = 1001 }]
        };
        const string url = "/api/customer-receipts/vouchers";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        request.Lines[1].Amount = 500;
        request.Lines[1].RaBillId = foreign.Id;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        request.Lines[1].RaBillId = second.Id;
        Assert.Equal(100m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        Assert.Equal(1000m, (await client.GetFromJsonAsync<RaBillResponse>($"/api/ra-bills/{first.Id}"))!.OpenAmount);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(url, request)).StatusCode);
        var posted = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var voucher = (await posted.Content.ReadFromJsonAsync<CustomerReceiptVoucherResponse>())!;
        Assert.Equal(800m, voucher.Amount);
        Assert.Equal(2, voucher.LineCount);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        Assert.Equal(900m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        Assert.Equal(700m, (await client.GetFromJsonAsync<RaBillResponse>($"/api/ra-bills/{first.Id}"))!.OpenAmount);
        Assert.Equal(500m, (await client.GetFromJsonAsync<RaBillResponse>($"/api/ra-bills/{second.Id}"))!.OpenAmount);
        var register = (await client.GetFromJsonAsync<PagedResult<CustomerReceiptVoucherResponse>>($"{url}?raBillId={second.Id}&pageSize=1"))!;
        Assert.Equal(1, register.Total);
        Assert.Equal(voucher.Id, Assert.Single(register.Items).Id);
        var day = (await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>($"/api/day-book?moneyAccountId={account.Id}"))!;
        Assert.Equal(1, day.Total);
        Assert.Equal(800m, Assert.Single(day.Items).Debit);
        var correction = new CustomerReceiptReversalRequest { ReversalDate = request.ReceiptDate, Reason = "Incorrect receipt" };
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/customer-receipt-reversals/receipt/{voucher.Lines[1].Id}", correction)).StatusCode);
        var reverse = await client.PostAsJsonAsync($"/api/customer-receipt-reversals/receipt/{voucher.Id}", correction);
        Assert.Equal(HttpStatusCode.Created, reverse.StatusCode);
        Assert.Equal(100m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        Assert.Equal(1000m, (await client.GetFromJsonAsync<RaBillResponse>($"/api/ra-bills/{first.Id}"))!.OpenAmount);
        Assert.Equal(1000m, (await client.GetFromJsonAsync<RaBillResponse>($"/api/ra-bills/{second.Id}"))!.OpenAmount);
        day = (await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>($"/api/day-book?moneyAccountId={account.Id}"))!;
        Assert.Equal(2, day.Total);
        Assert.Equal(800m, day.Items.Sum(x => x.Debit));
        Assert.Equal(800m, day.Items.Sum(x => x.Credit));
    }

    private static async Task<(RaBillResponse Bill, int CustomerId)> IssueRaBill(
        HttpClient client, int? existingCustomerId = null)
    {
        var n = Interlocked.Increment(ref _sequence);
        var customerId = existingCustomerId ?? 0;
        if (existingCustomerId is null)
        {
            var customerResponse = await client.PostAsJsonAsync("/api/customers",
                new CustomerRequest
                {
                    Code = $"REC-CUS-{n}", Name = $"Customer {n}",
                    ContactName = "Accounts", City = "Kanpur"
                });
            customerResponse.EnsureSuccessStatusCode();
            customerId = (await customerResponse.Content.ReadFromJsonAsync<CustomerResponse>())!.Id;
        }

        var projectResponse = await client.PostAsJsonAsync("/api/projects",
            new ProjectRequest
            {
                Code = $"REC-PROJ-{n}", Name = $"Receipt Project {n}",
                CustomerId = customerId, Location = "Kanpur",
                ManagerName = "Engineer", ContractValue = 100000
            });
        projectResponse.EnsureSuccessStatusCode();
        var project = (await projectResponse.Content.ReadFromJsonAsync<ProjectResponse>())!;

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
            new RaBillIssueRequest { CustomerId = customerId, MeasurementVerified = true });
        issueResponse.EnsureSuccessStatusCode();
        return (bill, customerId);
    }

    [Fact]
    public async Task DirectSupplierPaymentUpdatesPayableAndAccountAtomically()
    {
        using var client = _factory.CreateAuthenticatedClient();
        // Retain historical pending-payment coverage; new direct payment posts
        // against the remaining 800 without touching the earlier record.
        var existing = await RecordSupplierPayment(client);
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 1000));
        var insufficient = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 199));
        var request = new PurchasePaymentRequest
        {
            PurchaseInvoiceId = existing.PurchaseInvoiceId, PaymentDate = existing.PaymentDate,
            Amount = 200, Method = "Cash", Reference = Reference("DIRECT-PAY"),
            MoneyAccountId = insufficient.Id
        };
        const string url = "/api/purchase-payments";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        Assert.Equal(800m, (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{existing.PurchaseInvoiceId}"))!.Outstanding);
        Assert.Equal(199m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{insufficient.Id}"))!.Balance);
        request.MoneyAccountId = account.Id;
        var result = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        var payment = (await result.Content.ReadFromJsonAsync<PurchasePaymentResponse>())!;
        Assert.Equal((int?)account.Id, payment.MoneyAccountId);
        Assert.Equal(600m, (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{existing.PurchaseInvoiceId}"))!.Outstanding);
        Assert.Equal(800m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/supplier-payment-allocations",
            new SupplierPaymentAllocationRequest { PurchasePaymentId = payment.Id, MoneyAccountId = account.Id })).StatusCode);
        Assert.Equal(800m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
    }

    [Fact]
    public async Task SupplierVoucherRecordsFundsAndReversesAllInvoicesTogether()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var first = await RecordSupplierPayment(client);
        var second = await RecordSupplierPayment(client, first.SupplierId);
        var foreign = await RecordSupplierPayment(client);
        var account = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 1000));
        var tooSmall = await MoneyAccountApiTests.Create(client,
            MoneyAccountApiTests.NewAccount(MoneyAccountType.Cash, 799));
        var request = new PurchasePaymentVoucherRequest
        {
            PaymentDate = first.PaymentDate, Method = "Cash", Reference = Reference("PAY-VOUCHER"),
            Lines = [new() { PurchaseInvoiceId = first.PurchaseInvoiceId, Amount = 300 },
                new() { PurchaseInvoiceId = second.PurchaseInvoiceId, Amount = 801 }]
        };
        const string url = "/api/purchase-payments/vouchers";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        request.Lines[1].Amount = 500;
        request.Lines[1].PurchaseInvoiceId = foreign.PurchaseInvoiceId;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        request.Lines[1].PurchaseInvoiceId = second.PurchaseInvoiceId;
        Assert.Equal(800m, (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{first.PurchaseInvoiceId}"))!.Outstanding);
        using var viewer = _factory.CreateAuthenticatedClient(UserRoles.Viewer);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(url, request)).StatusCode);
        var posted = await client.PostAsJsonAsync(url, request);
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var voucher = (await posted.Content.ReadFromJsonAsync<PurchasePaymentVoucherResponse>())!;
        Assert.Equal(800m, voucher.Amount);
        Assert.Equal(2, voucher.LineCount);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(url, request)).StatusCode);
        Assert.Equal(500m, (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{first.PurchaseInvoiceId}"))!.Outstanding);
        Assert.Equal(300m, (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{second.PurchaseInvoiceId}"))!.Outstanding);
        Assert.Equal(1000m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        var fund = new SupplierPaymentAllocationRequest { PurchasePaymentId = voucher.Lines[1].Id, MoneyAccountId = account.Id };
        const string fundingUrl = "/api/supplier-payment-allocations";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(fundingUrl, fund)).StatusCode);
        fund.PurchasePaymentId = voucher.Id; fund.MoneyAccountId = tooSmall.Id;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(fundingUrl, fund)).StatusCode);
        fund.MoneyAccountId = account.Id;
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(fundingUrl, fund)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(fundingUrl, fund)).StatusCode);
        Assert.Equal(200m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        var register = (await client.GetFromJsonAsync<PagedResult<PurchasePaymentVoucherResponse>>($"{url}?purchaseInvoiceId={second.PurchaseInvoiceId}&status=Funded&pageSize=1"))!;
        Assert.Equal(1, register.Total);
        Assert.Equal(voucher.Id, Assert.Single(register.Items).Id);
        var day = (await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>($"/api/day-book?moneyAccountId={account.Id}"))!;
        Assert.Equal(1, day.Total);
        Assert.Equal(800m, Assert.Single(day.Items).Credit);
        var reverse = new SupplierPaymentReversalRequest { ReversalDate = first.PaymentDate, Reason = "Funding correction" };
        var reversalUrl = $"/api/supplier-payment-reversals/payment/{voucher.Id}";
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(reversalUrl, reverse)).StatusCode);
        reverse.FundsRestoredConfirmed = true;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/supplier-payment-reversals/payment/{voucher.Lines[1].Id}", reverse)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(reversalUrl, reverse)).StatusCode);
        Assert.Equal(1000m, (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!.Balance);
        Assert.Equal(800m, (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{first.PurchaseInvoiceId}"))!.Outstanding);
        Assert.Equal(800m, (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{second.PurchaseInvoiceId}"))!.Outstanding);
        day = (await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>($"/api/day-book?moneyAccountId={account.Id}"))!;
        Assert.Equal(2, day.Total);
        Assert.Equal(800m, day.Items.Sum(x => x.Debit));
        Assert.Equal(800m, day.Items.Sum(x => x.Credit));
    }

    private static async Task<PurchasePaymentResponse> RecordSupplierPayment(
        HttpClient client, int? existingSupplierId = null)
    {
        var n = Interlocked.Increment(ref _sequence);
        var supplierId = existingSupplierId ?? 0;
        if (existingSupplierId is null)
        {
            var supplierResponse = await client.PostAsJsonAsync("/api/suppliers",
                new SupplierRequest
                {
                    Code = $"REC-SUP-{n}", Name = $"Cement Vendor {n}",
                    ContactName = "Sales", City = "Kanpur"
                });
            supplierResponse.EnsureSuccessStatusCode();
            supplierId = (await supplierResponse.Content.ReadFromJsonAsync<SupplierResponse>())!.Id;
        }
        var projectResponse = await client.PostAsJsonAsync("/api/projects",
            new ProjectRequest
            {
                Code = $"REC-PRJ-{n}", Name = "Tower", CustomerId = await ProjectClientTestData.CreateAsync(client, "Owner"),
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
                Code = $"REC-MAT-{n}", Name = $"Cement {n}",
                Category = "Civil", Unit = "Bag",
                StandardRate = 100, ReorderLevel = 2
            });
        materialResponse.EnsureSuccessStatusCode();
        var material = (await materialResponse.Content.ReadFromJsonAsync<MaterialResponse>())!;
        var invoiceResponse = await client.PostAsJsonAsync("/api/purchase-invoices",
            new PurchaseInvoiceDraftRequest
            {
                SupplierId = supplierId, SiteId = site.Id,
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
