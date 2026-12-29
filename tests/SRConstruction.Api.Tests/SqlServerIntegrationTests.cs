using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Controllers;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using Xunit;

namespace SRConstruction.Api.Tests;

public sealed class SqlServerIntegrationTests
{
    [Fact]
    public async Task LegacyProjectReviewLinksClientsBeforeMandatoryMigration()
    {
        var configured = Environment.GetEnvironmentVariable("SR_SQL_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(configured))
            return;

        var connection = new SqlConnectionStringBuilder(configured)
        {
            InitialCatalog = "SRLegacyProjectReview_" + Guid.NewGuid().ToString("N")
        }.ConnectionString;
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = connection
                }));
        });
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
        try
        {
            await db.Database.MigrateAsync("20261201000100_LinkProjectCustomer");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT dbo.Projects (Code, Name, ClientName, Location, ManagerName, ContractValue, ProgressPercentage, IsActive)
                VALUES ('LEGACY', 'Legacy project', 'Previous client', 'Kanpur', 'Manager', 0, 0, 1)
                """);
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            const string email = "legacyreview@srconstruction.test";
            const string password = "LegacyReviewTest#42";
            var created = await users.CreateAsync(new AppUser
            {
                UserName = email, Email = email, FullName = "Test administrator", Role = UserRoles.Admin
            }, password);
            Assert.True(created.Succeeded);
            var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password });
            login.EnsureSuccessStatusCode();
            var session = await login.Content.ReadFromJsonAsync<LoginResponse>();
            Assert.NotNull(session);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);

            const string path = "/api/projects/legacy-clients";
            var review = await client.GetFromJsonAsync<LegacyProjectClientsController.LegacyClientReview>(path);
            Assert.NotNull(review);
            Assert.True(review.UpgradePending);
            var project = Assert.Single(review.Projects);
            Assert.Equal("Previous client", project.LegacyClientName);
            var site = new Site
            {
                ProjectId = project.Id, Code = "LEGACY-SITE", Name = "Existing site",
                Location = "Kanpur", SupervisorName = "Supervisor", WorkStage = "Active"
            };
            db.Sites.Add(site);
            await db.SaveChangesAsync();

            var create = await client.PostAsJsonAsync("/api/customers", new CustomerRequest { Code = "CLIENT", Name = "Confirmed client" });
            create.EnsureSuccessStatusCode();
            var customer = await create.Content.ReadFromJsonAsync<CustomerResponse>();
            Assert.NotNull(customer);
            var wrongCreate = await client.PostAsJsonAsync("/api/customers", new CustomerRequest { Code = "OTHER", Name = "Other client" });
            wrongCreate.EnsureSuccessStatusCode();
            var other = await wrongCreate.Content.ReadFromJsonAsync<CustomerResponse>();
            Assert.NotNull(other);
            var date = new DateOnly(2026, 12, 1);
            var bill = new RaBill
            {
                ProjectId = project.Id, BillNumber = "LEGACY-RA", BillDate = date,
                PeriodStart = date, PeriodEnd = date, CreatedByUserId = await users.Users.Select(u => u.Id).SingleAsync(),
                Issue = new RaBillIssue { CustomerId = customer.Id, CustomerName = customer.Name, Amount = 100 }
            };
            bill.Issue.IssuedByUserId = bill.CreatedByUserId;
            db.RaBills.Add(bill);
            await db.SaveChangesAsync();
            review = await client.GetFromJsonAsync<LegacyProjectClientsController.LegacyClientReview>(path);
            Assert.Equal(customer.Id, Assert.Single(review!.Projects).BillingCustomerId);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{path}/{project.Id}",
                new LegacyProjectClientsController.LinkRequest(other.Id))).StatusCode);
            var request = new LegacyProjectClientsController.LinkRequest(customer.Id);
            Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{path}/{project.Id}", request)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{path}/{project.Id}", request)).StatusCode);
            Assert.Empty((await client.GetFromJsonAsync<LegacyProjectClientsController.LegacyClientReview>(path))!.Projects);

            await db.Database.MigrateAsync();
            var migrated = await db.Projects.AsNoTracking().SingleAsync();
            Assert.Equal(project.Id, migrated.Id);
            Assert.Equal(customer.Id, migrated.CustomerId);
            var retainedSite = await db.Sites.AsNoTracking().SingleAsync();
            Assert.Equal(site.Id, retainedSite.Id);
            Assert.Equal(project.Id, retainedSite.ProjectId);
            Assert.Equal(customer.Id, await db.RaBillIssues.Select(issue => issue.CustomerId).SingleAsync());
            Assert.False((await client.GetFromJsonAsync<LegacyProjectClientsController.LegacyClientReview>(path))!.UpgradePending);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task RealSqlServer_EnforcesReceiptReturnPaymentAndConcurrentStockIssues()
    {
        var connectionString = Environment.GetEnvironmentVariable("SR_SQL_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
            return; // CI's SQL Server job supplies this; regular SQLite tests remain local-friendly.

        await WaitForSqlServer(connectionString);

        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new FixedTimeProvider(
                    new DateTimeOffset(2026, 11, 26, 11, 44, 59, TimeSpan.Zero))));
                services.RemoveAll<DbContextOptions<ConstructionDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<ConstructionDbContext>>();
                services.AddDbContext<ConstructionDbContext>(
                    options => options.UseSqlServer(connectionString));
            });
        });

        using var client = factory.CreateClient();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
            await db.Database.MigrateAsync();
            var applied = await db.Database.GetAppliedMigrationsAsync();
            Assert.Contains("20261114001000_AddRaBillDrafts", applied);
            Assert.Contains("20261114001100_AddCustomerMaster", applied);
            Assert.Contains("20261114001200_AddRaBillIssues", applied);
            Assert.Contains("20261114001300_AddSalesCreditNotes", applied);
            Assert.Contains("20261114001400_AddMoneyAccounts", applied);
            Assert.Contains("20261114001500_AddPaymentAllocations", applied);
            Assert.Contains("20261116001000_AddCustomerReceiptReversals", applied);
            Assert.Contains("20261117000200_AddBankReconciliation", applied);
            Assert.Contains("20261117000300_AddBankStatementMatchAudit", applied);
            Assert.Contains("20261117000400_AddInvoiceTaxPostings", applied);
            Assert.Contains("20261118000100_AddTaxAdjustmentsAndSupplierTds", applied);
            Assert.Contains("20261202000100_PurchaseDraftCancellation", applied);

            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            const string email = "sqladmin@srconstruction.test";
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                var created = await users.CreateAsync(new AppUser
                {
                    UserName = email, Email = email, FullName = "SQL Test Admin",
                    Role = UserRoles.Admin
                }, "StrongSqlTestPassword#42");
                Assert.True(created.Succeeded,
                    string.Join("; ", created.Errors.Select(e => e.Description)));
            }
        }

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest
            {
                Email = "sqladmin@srconstruction.test",
                Password = "StrongSqlTestPassword#42"
            });
        loginResponse.EnsureSuccessStatusCode();
        var login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.AccessToken);

        var concurrentUnits = await Task.WhenAll(
            client.PostAsJsonAsync("/api/material-catalog/units", new MaterialUnitRequest
            {
                Code = "SQL-CATALOG-U1", Name = "SQL Concurrent Unit", Symbol = "u", UnitType = "Count"
            }),
            client.PostAsJsonAsync("/api/material-catalog/units", new MaterialUnitRequest
            {
                Code = "SQL-CATALOG-U2", Name = "sql concurrent unit", Symbol = "u", UnitType = "Count"
            }));
        Assert.Single(concurrentUnits, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(concurrentUnits, x => x.StatusCode == HttpStatusCode.BadRequest);

        // Automatic numeric codes must not allow duplicate warehouse names under concurrent saves.
        var concurrentWarehouses = await Task.WhenAll(
            client.PostAsJsonAsync("/api/warehouses", new WarehouseRequest { Name = "SQL Duplicate Warehouse" }),
            client.PostAsJsonAsync("/api/warehouses", new WarehouseRequest { Name = " sql duplicate warehouse " }));
        Assert.Single(concurrentWarehouses, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(concurrentWarehouses, x => x.StatusCode == HttpStatusCode.Conflict);

        var concurrentGroups = await Task.WhenAll(
            client.PostAsJsonAsync("/api/material-catalog/classifications", new MaterialClassificationRequest
            {
                Code = "SQL-CATALOG-G1", Name = "SQL Concurrent Group", Level = "Group"
            }),
            client.PostAsJsonAsync("/api/material-catalog/classifications", new MaterialClassificationRequest
            {
                Code = "SQL-CATALOG-G2", Name = "sql concurrent group", Level = "Group"
            }));
        Assert.Single(concurrentGroups, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(concurrentGroups, x => x.StatusCode == HttpStatusCode.BadRequest);

        var mobileAttempts = await Task.WhenAll(
            client.PostAsJsonAsync("/api/customers", new CustomerRequest
            {
                Code = "SQL-MOBILE-CUSTOMER", Name = "Mobile Customer", Phone = "+91 98765-43210"
            }),
            client.PostAsJsonAsync("/api/suppliers", new SupplierRequest
            {
                Code = "SQL-MOBILE-SUPPLIER", Name = "Mobile Supplier", Phone = "9876543210"
            }));
        Assert.Single(mobileAttempts, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(mobileAttempts, x => x.StatusCode == HttpStatusCode.Conflict);

        // Concurrent master creation without supplied codes must allocate distinct plain numbers.
        var autoCustomers = await Task.WhenAll(
            client.PostAsJsonAsync("/api/customers", new CustomerRequest { Name = "Auto-number Alpha" }),
            client.PostAsJsonAsync("/api/customers", new CustomerRequest { Name = "Auto-number Beta" }));
        Assert.All(autoCustomers, item => Assert.Equal(HttpStatusCode.Created, item.StatusCode));
        var allocatedNumbers = new List<long>();
        foreach (var result in autoCustomers)
            allocatedNumbers.Add(long.Parse((await result.Content.ReadFromJsonAsync<CustomerResponse>())!.Code));
        allocatedNumbers.Sort();
        Assert.Equal(allocatedNumbers[0] + 1, allocatedNumbers[1]);

        var customer = await Create<CustomerResponse>(client, "/api/customers",
            new CustomerRequest
            {
                Code = "SQL-CUSTOMER-01", Name = "SQL Construction Owner",
                ContactName = "Accounts", Phone = "9000000001", City = "Kanpur"
            });
        Assert.True(customer.Id > 0);
        Assert.Null(customer.ReceivableBalance);

        var project = await Create<ProjectResponse>(client, "/api/projects",
            new ProjectRequest
            {
                Code = "SQL-PROJECT-01", Name = "SQL Construction",
                CustomerId = customer.Id, Location = "Kanpur",
                ManagerName = "Site Manager", ContractValue = 1000000
            });
        var site = await Create<SiteResponse>(client, "/api/sites",
            new SiteRequest
            {
                ProjectId = project.Id, Code = "SQL-SITE-01",
                Name = "SQL Site", Location = "Kanpur",
                SupervisorName = "Supervisor", WorkStage = "Foundation"
            });
        var material = await Create<MaterialResponse>(client, "/api/materials",
            new MaterialRequest
            {
                Code = "SQL-MATERIAL-01", Name = "Cement",
                Category = "Civil", Unit = "Bag",
                StandardRate = 75, ReorderLevel = 2
            });
        var supplier = await Create<SupplierResponse>(client, "/api/suppliers",
            new SupplierRequest
            {
                Code = "SQL-SUPPLIER-01", Name = "SQL Supplier",
                ContactName = "Contact", Phone = "9000000000", City = "Kanpur"
            });

        await Create<OpeningStockResponse>(client, "/api/opening-stock",
            new OpeningStockRequest
            {
                SiteId = site.Id, MaterialId = material.Id,
                Quantity = 10, UnitCost = 50
            });

        var invoice = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices",
            new PurchaseInvoiceDraftRequest
            {
                SiteId = site.Id, SupplierId = supplier.Id,
                InvoiceNumber = "SQL-INVOICE-01",
                InvoiceDate = new DateOnly(2026, 11, 14),
                Lines =
                [
                    new() { MaterialId = material.Id, Quantity = 10, UnitPrice = 100 }
                ]
            });
        var received = await client.PostAsync(
            $"/api/purchase-invoices/{invoice.Id}/receive", null);
        Assert.Equal(HttpStatusCode.Created, received.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsync(
                $"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);

        var openingAndReceipt = await StockBalance(client, site.Id, material.Id);
        Assert.Equal(20m, openingAndReceipt.Quantity);
        Assert.Equal(75m, openingAndReceipt.AverageCost);

        await Create<SiteMaterialIssueResponse>(client, "/api/site-material-issues",
            new SiteMaterialIssueRequest
            {
                SiteId = site.Id, MaterialId = material.Id, Quantity = 3,
                WorkFront = "Floor 1", IssuedTo = "Foreman"
            });

        var returned = await Create<PurchaseReturnResponse>(client,
            "/api/purchase-returns", new PurchaseReturnRequest
            {
                PurchaseInvoiceLineId = Assert.Single(invoice.Lines).Id,
                Quantity = 4, Reason = "Verified vendor return"
            });
        Assert.Equal(400m, returned.Amount);

        var history = await client.GetFromJsonAsync<PagedResult<PurchaseHistoryResponse>>(
            $"/api/purchase-history?projectId={project.Id}&materialId={material.Id}&fromDate=2026-11-14&toDate=2026-11-14");
        Assert.NotNull(history);
        var historyLine = Assert.Single(history.Items);
        Assert.Equal(invoice.Id, historyLine.PurchaseInvoiceId);
        Assert.Equal(6m, historyLine.NetQuantity);
        Assert.Equal(600m, historyLine.NetAmount);

        var payment = await Create<PurchasePaymentResponse>(client, "/api/purchase-payments",
            new PurchasePaymentRequest
            {
                PurchaseInvoiceId = invoice.Id, Amount = 200,
                PaymentDate = new DateOnly(2026, 11, 14),
                Method = "Cash", Reference = "SQL-PAY-001"
            });
        Assert.True(payment.Id > 0);
        var payable = await client.GetFromJsonAsync<PurchaseInvoiceResponse>(
            $"/api/purchase-invoices/{invoice.Id}");
        Assert.NotNull(payable);
        Assert.Equal(400m, payable.Outstanding);
        Assert.Equal(13m, (await StockBalance(client, site.Id, material.Id)).Quantity);

        var raBill = await Create<RaBillResponse>(client, "/api/ra-bills",
            new RaBillDraftRequest
            {
                ProjectId = project.Id,
                BillNumber = "SQL-RA-001",
                BillDate = new DateOnly(2026, 11, 14),
                PeriodStart = new DateOnly(2026, 11, 1),
                PeriodEnd = new DateOnly(2026, 11, 12),
                Lines =
                [
                    new() { Description = "Concrete work", Unit = "m3",
                            Quantity = 2, Rate = 500 }
                ]
            });
        Assert.Equal("Draft", raBill.Status);
        Assert.Equal(1000m, raBill.Amount);
        var issuedRa = await Create<RaBillIssueResponse>(client,
            $"/api/ra-bills/{raBill.Id}/issue",
            new RaBillIssueRequest
            {
                CustomerId = customer.Id, MeasurementVerified = true
            });
        Assert.True(issuedRa.Id > 0);
        Assert.Equal(customer.Id, issuedRa.CustomerId);
        Assert.Equal(1000m, issuedRa.Amount);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync($"/api/ra-bills/{raBill.Id}/issue",
                new RaBillIssueRequest
                {
                    CustomerId = customer.Id, MeasurementVerified = true
                })).StatusCode);
        var salesHistory = await client.GetFromJsonAsync<PagedResult<RaBillResponse>>(
            $"/api/sales-history?customerId={customer.Id}&projectId={project.Id}");
        Assert.NotNull(salesHistory);
        var issuedLine = Assert.Single(salesHistory.Items);
        Assert.Equal("Issued", issuedLine.Status);
        Assert.Equal(1000m, issuedLine.Amount);

        var credit = await Create<SalesCreditNoteResponse>(client,
            "/api/sales-credit-notes", new SalesCreditNoteRequest
            {
                RaBillId = raBill.Id, CreditNumber = "SQL-CREDIT-001",
                CreditDate = new DateOnly(2026, 11, 14),
                Amount = 150, Reason = "Verified measurement reduction"
            });
        Assert.True(credit.Id > 0);
        Assert.Equal(150m, credit.Amount);
        var billAfterCredit = await client.GetFromJsonAsync<RaBillResponse>(
            $"/api/ra-bills/{raBill.Id}");
        Assert.NotNull(billAfterCredit);
        Assert.Equal(150m, billAfterCredit.CreditedAmount);
        Assert.Equal(850m, billAfterCredit.OpenAmount);

        var customerLedger = await client.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>(
            $"/api/customer-ledger?customerId={customer.Id}");
        Assert.NotNull(customerLedger);
        Assert.Equal(2, customerLedger.Total);
        Assert.Equal(850m, customerLedger.Items.Last().Balance);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/sales-credit-notes",
                new SalesCreditNoteRequest
                {
                    RaBillId = raBill.Id, CreditNumber = "SQL-CREDIT-002",
                    CreditDate = new DateOnly(2026, 11, 14),
                    Amount = 900, Reason = "Over credit"
                })).StatusCode);

        // Both calls see 13 before posting; transactional locks must allow only one.
        var issue = new SiteMaterialIssueRequest
        {
            SiteId = site.Id, MaterialId = material.Id, Quantity = 8,
            WorkFront = "Floor 2", IssuedTo = "Foreman"
        };
        var results = await Task.WhenAll(
            client.PostAsJsonAsync("/api/site-material-issues", issue),
            client.PostAsJsonAsync("/api/site-material-issues", issue));
        Assert.Contains(results, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Contains(results, x => x.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(5m, (await StockBalance(client, site.Id, material.Id)).Quantity);

        var cashAccount = await Create<MoneyAccountResponse>(client,
            "/api/money-accounts", new MoneyAccountRequest
            {
                Code = "SQL-CASH-01", Name = "SQL Office Cash",
                Type = MoneyAccountType.Cash,
                OpeningDate = new DateOnly(2026, 11, 1),
                OpeningBalance = 100
            });
        var bankAccount = await Create<MoneyAccountResponse>(client,
            "/api/money-accounts", new MoneyAccountRequest
            {
                Code = "SQL-BANK-01", Name = "SQL Company Bank",
                Type = MoneyAccountType.Bank, BankName = "Test Bank",
                AccountLast4 = "1234", OpeningDate = new DateOnly(2026, 11, 1),
                OpeningBalance = 20
            });
        Assert.True(cashAccount.Id > 0 && bankAccount.Id > 0);
        var firstTransfer = new MoneyTransferRequest
        {
            FromAccountId = cashAccount.Id, ToAccountId = bankAccount.Id,
            Reference = "SQL-TR-001", TransferDate = new DateOnly(2026, 11, 14),
            Amount = 80
        };
        var secondTransfer = new MoneyTransferRequest
        {
            FromAccountId = cashAccount.Id, ToAccountId = bankAccount.Id,
            Reference = "SQL-TR-002", TransferDate = new DateOnly(2026, 11, 14),
            Amount = 80
        };
        var transferResults = await Task.WhenAll(
            client.PostAsJsonAsync("/api/money-transfers", firstTransfer),
            client.PostAsJsonAsync("/api/money-transfers", secondTransfer));
        Assert.Single(transferResults,
            x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(transferResults,
            x => x.StatusCode == HttpStatusCode.Conflict);

        var afterCash = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cashAccount.Id}");
        var afterBank = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bankAccount.Id}");
        Assert.NotNull(afterCash);
        Assert.NotNull(afterBank);
        Assert.Equal(20m, afterCash.Balance);
        Assert.Equal(100m, afterBank.Balance);
        Assert.Equal(120m, afterCash.Balance + afterBank.Balance);

        var customerReceipt = await Create<CustomerReceiptResponse>(client,
            "/api/customer-receipts", new CustomerReceiptRequest
            {
                RaBillId = raBill.Id, MoneyAccountId = bankAccount.Id,
                Reference = "SQL-RCPT-001",
                ReceiptDate = new DateOnly(2026, 11, 14),
                Amount = 300, Notes = "Customer paid by bank"
            });
        Assert.True(customerReceipt.Id > 0);
        Assert.Equal(customer.Id, customerReceipt.CustomerId);
        var afterReceipt = await client.GetFromJsonAsync<RaBillResponse>(
            $"/api/ra-bills/{raBill.Id}");
        Assert.NotNull(afterReceipt);
        Assert.Equal(550m, afterReceipt.OpenAmount);
        var ledgerAfterReceipt = await client.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>(
            $"/api/customer-ledger?customerId={customer.Id}");
        Assert.NotNull(ledgerAfterReceipt);
        Assert.Equal(3, ledgerAfterReceipt.Total);
        Assert.Equal(550m, ledgerAfterReceipt.Items.Last().Balance);

        var bankToCash = await Create<MoneyTransferResponse>(client,
            "/api/money-transfers", new MoneyTransferRequest
            {
                FromAccountId = bankAccount.Id, ToAccountId = cashAccount.Id,
                Reference = "SQL-TR-003", TransferDate = new DateOnly(2026, 11, 14),
                Amount = 230
            });
        Assert.True(bankToCash.Id > 0);

        var allocation = await Create<SupplierPaymentAllocationResponse>(client,
            "/api/supplier-payment-allocations",
            new SupplierPaymentAllocationRequest
            {
                PurchasePaymentId = payment.Id, MoneyAccountId = cashAccount.Id
            });
        Assert.Equal(payment.Amount, allocation.Amount);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/supplier-payment-allocations",
                new SupplierPaymentAllocationRequest
                {
                    PurchasePaymentId = payment.Id, MoneyAccountId = cashAccount.Id
                })).StatusCode);

        var cashEnd = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{cashAccount.Id}");
        var bankEnd = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bankAccount.Id}");
        Assert.NotNull(cashEnd);
        Assert.NotNull(bankEnd);
        Assert.Equal(50m, cashEnd.Balance);
        Assert.Equal(170m, bankEnd.Balance);
        Assert.Equal(220m, cashEnd.Balance + bankEnd.Balance);

        var supplierLedger = await client.GetFromJsonAsync<PagedResult<SupplierLedgerEntryResponse>>(
            $"/api/supplier-ledger?supplierId={supplier.Id}");
        Assert.NotNull(supplierLedger);
        Assert.Equal(3, supplierLedger.Total);
        Assert.Equal(400m, supplierLedger.Items.Last().Balance);

        var customerOutstanding = await client.GetFromJsonAsync<
            PagedResult<OutstandingReportResponse>>(
            $"/api/outstanding-report?type=Customer&search={customer.Code}");
        Assert.NotNull(customerOutstanding);
        var customerBalance = Assert.Single(customerOutstanding.Items);
        Assert.Equal(customer.Id, customerBalance.PartyId);
        Assert.Equal("Customer", customerBalance.Type);
        Assert.Equal(550m, customerBalance.Outstanding);
        Assert.Equal(1, customerBalance.OpenDocuments);
        Assert.NotNull(customerBalance.LastActivity);

        var supplierOutstanding = await client.GetFromJsonAsync<
            PagedResult<OutstandingReportResponse>>(
            $"/api/outstanding-report?type=Supplier&search={supplier.Code}");
        Assert.NotNull(supplierOutstanding);
        var supplierBalance = Assert.Single(supplierOutstanding.Items);
        Assert.Equal(supplier.Id, supplierBalance.PartyId);
        Assert.Equal("Supplier", supplierBalance.Type);
        Assert.Equal(400m, supplierBalance.Outstanding);
        Assert.Equal(1, supplierBalance.OpenDocuments);
        Assert.Equal(supplierLedger.Items.Last().Balance, supplierBalance.Outstanding);

        var dayBook = await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>(
            "/api/day-book?fromDate=2026-11-14&toDate=2026-11-14");
        Assert.NotNull(dayBook);
        Assert.Equal(6, dayBook.Total);
        Assert.Equal(610m, dayBook.Items.Sum(x => x.Debit));
        Assert.Equal(510m, dayBook.Items.Sum(x => x.Credit));
        var dashboard=(await client.GetFromJsonAsync<DashboardActivityResponse>("/api/dashboard/activity"))!;
        var dashboardDay=dashboard.Days.Single(d=>d.Date==new DateOnly(2026,11,14));
        var external=dayBook.Items.Where(x=>x.Type is not ("Transfer In" or "Transfer Out")).ToList();
        Assert.Equal(external.Sum(x=>x.Debit),dashboardDay.MoneyIn);
        Assert.Equal(external.Sum(x=>x.Credit),dashboardDay.MoneyOut);
        Assert.Equal(dashboard.Days.Sum(x=>x.MoneyIn),dashboard.MoneyIn);
        Assert.Equal(dashboard.Days.Sum(x=>x.MoneyOut),dashboard.MoneyOut);
        Assert.DoesNotContain(dashboard.Recent,x=>x.Kind.Contains("transfer",StringComparison.OrdinalIgnoreCase));


        var reversalRequest = new CustomerReceiptReversalRequest
        {
            ReversalDate = new DateOnly(2026, 11, 15),
            Reason = "Duplicate bank receipt entered"
        };
        var reversalPath = $"/api/customer-receipt-reversals/receipt/{customerReceipt.Id}";
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(reversalPath, reversalRequest)).StatusCode);

        var fundingAccount = await Create<MoneyAccountResponse>(client,
            "/api/money-accounts", new MoneyAccountRequest
            {
                Code = "SQL-REV-FUND", Name = "Correction Funding Account",
                Type = MoneyAccountType.Bank, BankName = "Test Bank",
                OpeningDate = new DateOnly(2026, 11, 1),
                OpeningBalance = 400
            });
        await Create<MoneyTransferResponse>(client,
            "/api/money-transfers", new MoneyTransferRequest
            {
                FromAccountId = fundingAccount.Id, ToAccountId = bankAccount.Id,
                Reference = "SQL-TR-REV", TransferDate = new DateOnly(2026, 11, 14),
                Amount = 150
            });

        var attempts = await Task.WhenAll(
            client.PostAsJsonAsync(reversalPath, reversalRequest),
            client.PostAsJsonAsync(reversalPath, reversalRequest));
        Assert.Single(attempts, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(attempts, x => x.StatusCode == HttpStatusCode.Conflict);

        var savedReceipt = await client.GetFromJsonAsync<CustomerReceiptResponse>(
            $"/api/customer-receipts/{customerReceipt.Id}");
        Assert.NotNull(savedReceipt);
        Assert.True(savedReceipt.IsReversed);

        var revisedBill = await client.GetFromJsonAsync<RaBillResponse>(
            $"/api/ra-bills/{raBill.Id}");
        Assert.NotNull(revisedBill);
        Assert.Equal(850m, revisedBill.OpenAmount);
        var revisedBank = await client.GetFromJsonAsync<MoneyAccountResponse>(
            $"/api/money-accounts/{bankAccount.Id}");
        Assert.NotNull(revisedBank);
        Assert.Equal(20m, revisedBank.Balance);

        var updatedLedger = await client.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>(
            $"/api/customer-ledger?customerId={customer.Id}");
        Assert.NotNull(updatedLedger);
        Assert.Equal(4, updatedLedger.Total);
        Assert.Equal("Receipt Reversal", updatedLedger.Items.Last().Type);
        Assert.Equal(850m, updatedLedger.Items.Last().Balance);

        var revisedOutstanding = await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
            $"/api/outstanding-report?type=Customer&search={customer.Code}");
        Assert.NotNull(revisedOutstanding);
        Assert.Equal(850m, Assert.Single(revisedOutstanding.Items).Outstanding);
        var reversalDayBook = await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>(
            "/api/day-book?fromDate=2026-11-15&toDate=2026-11-15");
        Assert.NotNull(reversalDayBook);
        var reversalEntry = Assert.Single(reversalDayBook.Items);
        Assert.Equal("Receipt Reversal", reversalEntry.Type);
        Assert.Equal(300m, reversalEntry.Credit);
        using (var auditScope = factory.Services.CreateScope())
        {
            var db = auditScope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
            var audit = await db.CustomerReceiptReversals.AsNoTracking()
                .SingleAsync(x => x.CustomerReceiptId == customerReceipt.Id);
            Assert.True(audit.Id > 0);
            Assert.Equal(reversalRequest.ReversalDate, audit.ReversalDate);
            Assert.Equal(reversalRequest.Reason, audit.Reason);
            Assert.NotEqual(default, audit.PostedUtc);
            var postedBy = await db.Users.AsNoTracking()
                .SingleAsync(x => x.Id == audit.PostedByUserId);
            Assert.Equal("sqladmin@srconstruction.test", postedBy.Email);
        }

        // Use separate invoices and a new warehouse so the earlier regression balances
        // stay intact. Real SQL Server must serialize all three competing draft actions.
        var raceWarehouse = await Create<WarehouseResponse>(client, "/api/warehouses",
            new WarehouseRequest { Code = "SQL-PUR-RACE", Name = "Purchase race warehouse", Location = "Kanpur" });
        var beforeSite = (await StockBalance(client, site.Id, material.Id)).Quantity;
        var beforeLedger = (await client.GetFromJsonAsync<PagedResult<SupplierLedgerEntryResponse>>(
            $"/api/supplier-ledger?supplierId={supplier.Id}&pageSize=100"))!.Items.Sum(x => x.Credit - x.Debit);
        decimal expectedSite = 0, expectedWarehouse = 0, expectedPayable = 0;

        PurchaseInvoiceDraftRequest RaceDraft(string number, bool warehouse, decimal quantity = 3) => new()
        {
            SupplierId = supplier.Id, SiteId = warehouse ? null : site.Id,
            WarehouseId = warehouse ? raceWarehouse.Id : null,
            InvoiceNumber = number, InvoiceDate = new DateOnly(2026, 12, 2),
            Lines = [new() { MaterialId = material.Id, Quantity = quantity, UnitPrice = 100 }]
        };
        var cancelRequest = new PurchaseDraftCancellationRequest { Reason = "Concurrent draft correction" };
        async Task<HttpStatusCode> DraftAction(PurchaseInvoiceResponse draft, string action, object? body = null)
        {
            using var message = new HttpRequestMessage(action == "edit" ? HttpMethod.Put : HttpMethod.Post,
                $"/api/purchase-invoices/{draft.Id}" + (action == "edit" ? "" : "/" + action));
            Assert.False(string.IsNullOrWhiteSpace(draft.DraftVersion));
            message.Headers.TryAddWithoutValidation("If-Match", "\"" + draft.DraftVersion + "\"");
            if (body is not null) message.Content = JsonContent.Create(body);
            using var result = await client.SendAsync(message);
            Assert.True(result.IsSuccessStatusCode || result.StatusCode == HttpStatusCode.Conflict,
                $"{action}: {result.StatusCode} {await result.Content.ReadAsStringAsync()}");
            return result.StatusCode;
        }
        async Task<PurchaseInvoiceResponse> ReadRace(PurchaseInvoiceResponse draft) =>
            (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{draft.Id}"))!;

        foreach (var warehouse in new[] { false, true })
        {
            var suffix = warehouse ? "WH" : "SITE";
            // Cancel versus receive: exactly one final state and at most one receipt.
            var draft = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices", RaceDraft("SQL-C-R-" + suffix, warehouse));
            var race = await Task.WhenAll(DraftAction(draft, "cancel", cancelRequest), DraftAction(draft, "receive"));
            Assert.Single(race, x => x == HttpStatusCode.Conflict);
            var final = await ReadRace(draft);
            if (race[0] == HttpStatusCode.OK)
            {
                Assert.Equal("Cancelled", final.Status);
                Assert.Null(final.Outstanding);
                Assert.NotNull(final.CancelledUtc);
            }
            else
            {
                Assert.Equal(HttpStatusCode.Created, race[1]);
                Assert.Equal("Received", final.Status);
                Assert.Equal(300m, final.Outstanding);
                if (warehouse) expectedWarehouse += 3; else expectedSite += 3;
                expectedPayable += 300;
            }

            // Edit versus receipt: a stale reviewed version may never post changed quantities.
            draft = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices", RaceDraft("SQL-E-R-" + suffix, warehouse));
            race = await Task.WhenAll(DraftAction(draft, "edit", RaceDraft(draft.InvoiceNumber, warehouse, 7)), DraftAction(draft, "receive"));
            Assert.Single(race, x => x == HttpStatusCode.Conflict);
            final = await ReadRace(draft);
            if (race[0] == HttpStatusCode.OK)
            {
                Assert.Equal("Draft", final.Status);
                Assert.Equal(700m, final.Amount);
                Assert.Null(final.Outstanding);
                Assert.Equal(HttpStatusCode.OK, await DraftAction(final, "cancel", cancelRequest));
            }
            else
            {
                Assert.Equal(HttpStatusCode.Created, race[1]);
                Assert.Equal("Received", final.Status);
                Assert.Equal(300m, final.Outstanding);
                if (warehouse) expectedWarehouse += 3; else expectedSite += 3;
                expectedPayable += 300;
            }

            // Edit versus cancel: cancellation must not discard an unreviewed edit.
            draft = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices", RaceDraft("SQL-E-C-" + suffix, warehouse));
            race = await Task.WhenAll(DraftAction(draft, "edit", RaceDraft(draft.InvoiceNumber, warehouse, 7)), DraftAction(draft, "cancel", cancelRequest));
            Assert.Single(race, x => x == HttpStatusCode.Conflict);
            final = await ReadRace(draft);
            if (race[0] == HttpStatusCode.OK)
            {
                Assert.Equal("Draft", final.Status);
                Assert.Equal(700m, final.Amount);
                Assert.Equal(HttpStatusCode.OK, await DraftAction(final, "cancel", cancelRequest));
            }
            else
            {
                Assert.Equal(HttpStatusCode.OK, race[1]);
                Assert.Equal("Cancelled", final.Status);
                Assert.Equal(300m, final.Amount);
            }
            Assert.Null(final.Outstanding);

            // The SQL filtered unique index must release the cancelled number, not
            // permit two active documents. Keep both cancelled audit records.
            var replace = RaceDraft("SQL-VOID-" + suffix, warehouse);
            draft = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices", replace);
            Assert.Equal(HttpStatusCode.OK, await DraftAction(draft, "cancel", cancelRequest));
            var replacement = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices", replace);
            Assert.NotEqual(draft.Id, replacement.Id);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/purchase-invoices", replace)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, await DraftAction(replacement, "cancel", cancelRequest));
        }
        Assert.Equal(beforeSite + expectedSite, (await StockBalance(client, site.Id, material.Id)).Quantity);
        var warehouseBalance = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?warehouseId={raceWarehouse.Id}&materialId={material.Id}"))!;
        Assert.Equal(expectedWarehouse, warehouseBalance.Items.Sum(x => x.Quantity));
        var afterLedger = (await client.GetFromJsonAsync<PagedResult<SupplierLedgerEntryResponse>>(
            $"/api/supplier-ledger?supplierId={supplier.Id}&pageSize=100"))!;
        Assert.Equal(beforeLedger + expectedPayable, afterLedger.Items.Sum(x => x.Credit - x.Debit));
        using (var verificationScope = factory.Services.CreateScope())
        {
            var db = verificationScope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
            var races = await db.PurchaseInvoices.AsNoTracking().Include(x => x.Receipt)
                .Where(x => x.InvoiceNumber.StartsWith("SQL-C-R-") || x.InvoiceNumber.StartsWith("SQL-E-R-") ||
                    x.InvoiceNumber.StartsWith("SQL-E-C-") || x.InvoiceNumber.StartsWith("SQL-VOID-")).ToListAsync();
            Assert.Equal(10, races.Count);
            Assert.All(races, x => Assert.True((x.Receipt != null) ^ x.CancelledUtc.HasValue));
            Assert.All(races.Where(x => x.CancelledUtc.HasValue), x =>
            {
                Assert.NotNull(x.CancelledByUserId);
                Assert.Equal(cancelRequest.Reason, x.CancellationReason);
            });
        }

        await VerifyTransferConcurrency(client, customer.Id);
        await VerifyIssueVoucherConcurrency(client, customer.Id);
        await VerifyPurchaseStockConcurrency(client, site.Id, raceWarehouse.Id, supplier.Id);
        await VerifySupplierReconciliation(client, site.Id, raceWarehouse.Id);
        await VerifyCustomerClosingReconciliation(client);
        await VerifySupplierClosingRace(client, customer.Id);
        await VerifyDashboardFinancialTotals(client);
        await VerifyConcurrentStaffAdministration(client, factory);
        if (Environment.GetEnvironmentVariable("SR_SQL_TEST_BACKUP_RESTORE") == "1")
        {
            await VerifyBackupRestore(client, connectionString);
            // VerifyBackupRestore has already checked the disposable CI environment.
            await VerifyLargeStockReadPerformance(client, factory, login.User.Id);
            await VerifyLargeFinancialReadPerformance(client, factory, login.User.Id);
        }
    }

    private static async Task VerifyLargeFinancialReadPerformance(HttpClient client,
        WebApplicationFactory<Program> factory, int userId)
    {
        const int count = 10000;
        const int size = 100;
        const string prefix = "SQL-FIN-PERF";
        var date = new DateOnly(2026, 11, 25);
        var start = new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc);
        async Task<decimal> Summary(string path)
        {
            using var response = await client.GetAsync(path);
            response.EnsureSuccessStatusCode();
            using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("amount").GetDecimal();
        }
        const string customerSummary = "/api/outstanding-report/summary?type=Customer";
        const string supplierSummary = "/api/outstanding-report/summary?type=Supplier";
        const string bankSummary = "/api/money-accounts/summary?type=Bank";
        var beforeCustomer = await Summary(customerSummary);
        var beforeSupplier = await Summary(supplierSummary);
        var beforeBank = await Summary(bankSummary);
        int customerId, supplierId, projectId, accountId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
            var customer = new Customer { Code = prefix + "-C", Name = prefix + " Customer" };
            var supplier = new Supplier { Code = prefix + "-S", Name = prefix + " Supplier" };
            var warehouse = new Warehouse { Code = prefix + "-W", Name = "Financial benchmark warehouse", Location = "Kanpur" };
            var material = new Material { Code = prefix + "-M", Name = "Benchmark material", Category = "Civil", Unit = "Bag", StandardRate = 500m };
            var account = new MoneyAccount { Code = prefix + "-B", Name = "Financial benchmark bank",
                Type = MoneyAccountType.Bank, BankName = "Synthetic bank", OpeningDate = date,
                OpeningBalance = 1000m, CreatedByUserId = userId, CreatedUtc = start };
            db.AddRange(customer, supplier, warehouse, material, account);
            await db.SaveChangesAsync();
            var project = new Project { Code = prefix + "-P", Name = "Financial benchmark project",
                CustomerId = customer.Id, Location = "Kanpur", ManagerName = "Benchmark",
                ContractValue = count * 1000m };
            db.Projects.Add(project);
            await db.SaveChangesAsync();
            customerId = customer.Id; supplierId = supplier.Id; projectId = project.Id; accountId = account.Id;
            // Synthetic committed graphs isolate read performance from individual posting latency.
            // Each document is distinct, has one line and one partial funded payment or receipt.
            foreach (var batch in Enumerable.Range(1, count).Chunk(200))
            {
                foreach (var i in batch)
                {
                    var number = i.ToString("D5");
                    var time = start.AddSeconds(i * 4);
                    db.PurchaseInvoices.Add(new PurchaseInvoice
                    {
                        SupplierId = supplierId, WarehouseId = warehouse.Id, InvoiceNumber = prefix + "-PI-" + number,
                        InvoiceDate = date, CreatedByUserId = userId, CreatedUtc = time,
                        Lines = [new PurchaseInvoiceLine { MaterialId = material.Id, Quantity = 1m, UnitPrice = 500m, Unit = "Bag" }],
                        Receipt = new PurchaseReceipt { ReceivedByUserId = userId, ReceivedUtc = time },
                        Payments = [new PurchasePayment {
                            Amount = 300m, PaymentDate = date, Method = "BankTransfer",
                            Reference = prefix + "-SP-" + number, RecordedUtc = time.AddSeconds(3), RecordedByUserId = userId,
                            Allocation = new SupplierPaymentAllocation { MoneyAccountId = accountId,
                                AllocatedUtc = time.AddSeconds(3), AllocatedByUserId = userId }
                        }]
                    });
                    db.RaBills.Add(new RaBill
                    {
                        ProjectId = projectId, BillNumber = prefix + "-RA-" + number, BillDate = date,
                        PeriodStart = date, PeriodEnd = date, CreatedByUserId = userId, CreatedUtc = time,
                        Lines = [new RaBillLine { Description = "Measured work", Unit = "Sqm", Quantity = 1m, Rate = 1000m }],
                        Issue = new RaBillIssue { CustomerId = customerId, CustomerName = customer.Name,
                            Amount = 1000m, IssuedByUserId = userId, IssuedUtc = time.AddSeconds(1),
                            Receipts = [new CustomerReceipt { MoneyAccountId = accountId,
                                Reference = prefix + "-CR-" + number, ReceiptDate = date, Amount = 600m,
                                PostedByUserId = userId, PostedUtc = time.AddSeconds(2) }]
                        }
                    });
                }
                await db.SaveChangesAsync();
                db.ChangeTracker.Clear();
            }
        }

        async Task Measure<T>(string label, string path, Action<T> verify)
        {
            verify((await client.GetFromJsonAsync<T>(path))!);
            var timings = new List<double>();
            for (var i = 0; i < 5; i++)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var result = (await client.GetFromJsonAsync<T>(path))!;
                sw.Stop();
                verify(result);
                timings.Add(sw.Elapsed.TotalMilliseconds);
            }
            timings.Sort();
            Console.WriteLine(FormattableString.Invariant(
                $"SR_FIN_PERF {label}: documents_per_type={count}, samples=5, median_ms={timings[2]:F2}, max_ms={timings[^1]:F2}"));
        }
        void Page<T>(PagedResult<T> rows, int total)
        {
            Assert.Equal(total, rows.Total);
            Assert.Equal(size, rows.Items.Count);
        }
        foreach (var page in new[] { 1, count / size })
        {
            var query = $"&page={page}&pageSize={size}";
            await Measure<PagedResult<PurchaseInvoiceResponse>>($"purchase_page_{page}",
                $"/api/purchase-invoices?supplierId={supplierId}&status=Received" + query, rows =>
                {
                    Page(rows, count);
                    Assert.All(rows.Items, x => { Assert.Equal(500m, x.Amount); Assert.Equal(200m, x.Outstanding!.Value); });
                });
            await Measure<PagedResult<RaBillResponse>>($"ra_page_{page}",
                $"/api/ra-bills?projectId={projectId}&status=Issued" + query, rows =>
                {
                    Page(rows, count);
                    Assert.All(rows.Items, x => { Assert.Equal(1000m, x.Amount); Assert.Equal(400m, x.OpenAmount!.Value); });
                });
            await Measure<PagedResult<CustomerReceiptVoucherResponse>>($"receipts_page_{page}",
                $"/api/customer-receipts/vouchers?customerId={customerId}" + query, rows =>
                {
                    Page(rows, count);
                    Assert.All(rows.Items, x => { Assert.Equal(600m, x.Amount); Assert.Equal(1, x.LineCount); });
                });
            await Measure<PagedResult<PurchasePaymentVoucherResponse>>($"payments_page_{page}",
                $"/api/purchase-payments/vouchers?search={prefix}-SP-&status=Funded" + query, rows =>
                {
                    Page(rows, count);
                    Assert.All(rows.Items, x => { Assert.Equal(300m, x.Amount); Assert.Equal(1, x.LineCount); });
                });
        }
        foreach (var page in new[] { 1, 2 * count / size })
        {
            var query = $"&page={page}&pageSize={size}";
            await Measure<PagedResult<CustomerLedgerEntryResponse>>($"customer_ledger_page_{page}",
                $"/api/customer-ledger?customerId={customerId}" + query, rows =>
                {
                    Page(rows, 2 * count);
                    Assert.Equal(size / 2 * 1000m, rows.Items.Sum(x => x.Debit));
                    Assert.Equal(size / 2 * 600m, rows.Items.Sum(x => x.Credit));
                    Assert.Equal(page * size / 2 * 400m, rows.Items.Last().Balance);
                });
            await Measure<PagedResult<SupplierLedgerEntryResponse>>($"supplier_ledger_page_{page}",
                $"/api/supplier-ledger?supplierId={supplierId}" + query, rows =>
                {
                    Page(rows, 2 * count);
                    Assert.Equal(size / 2 * 500m, rows.Items.Sum(x => x.Credit));
                    Assert.Equal(size / 2 * 300m, rows.Items.Sum(x => x.Debit));
                    Assert.Equal(page * size / 2 * 200m, rows.Items.Last().Balance);
                });
            await Measure<PagedResult<DayBookEntryResponse>>($"day_book_page_{page}",
                $"/api/day-book?moneyAccountId={accountId}" + query, rows =>
                {
                    Page(rows, 2 * count);
                    Assert.Equal(size / 2 * 600m, rows.Items.Sum(x => x.Debit));
                    Assert.Equal(size / 2 * 300m, rows.Items.Sum(x => x.Credit));
                });
        }
        foreach (var type in new[] { "Customer", "Supplier" })
        {
            await Measure<PagedResult<OutstandingReportResponse>>($"outstanding_{type}",
                $"/api/outstanding-report?type={type}&search={prefix}", rows =>
                {
                    Assert.Equal(1, rows.Total);
                    var row = Assert.Single(rows.Items);
                    Assert.Equal(count, row.OpenDocuments);
                    Assert.Equal(count * (type == "Customer" ? 1000m : 500m), row.Billed);
                    Assert.Equal(count * (type == "Customer" ? 600m : 300m), row.Paid);
                    Assert.Equal(count * (type == "Customer" ? 400m : 200m), row.Outstanding);
                });
        }
        await Measure<System.Text.Json.JsonElement>("dashboard_customer", customerSummary,
            x => Assert.Equal(beforeCustomer + count * 400m, x.GetProperty("amount").GetDecimal()));
        await Measure<System.Text.Json.JsonElement>("dashboard_supplier", supplierSummary,
            x => Assert.Equal(beforeSupplier + count * 200m, x.GetProperty("amount").GetDecimal()));
        await Measure<System.Text.Json.JsonElement>("dashboard_bank", bankSummary,
            x => Assert.Equal(beforeBank + 1000m + count * 300m, x.GetProperty("amount").GetDecimal()));
        await Measure<MoneyAccountResponse>("bank_balance", $"/api/money-accounts/{accountId}",
            x => Assert.Equal(1000m + count * 300m, x.Balance));
    }

    private static async Task VerifyLargeStockReadPerformance(HttpClient client,
        WebApplicationFactory<Program> factory, int userId)
    {
        const int count = 10000;
        const int size = 100;
        const string prefix = "SQL-PERF-MAT-";
        var warehouse = await Create<WarehouseResponse>(client, "/api/warehouses", new WarehouseRequest
        {
            Code = "SQL-PERF-WH", Name = "Performance fixture warehouse", Location = "Kanpur"
        });
        const string companyPath = "/api/stock/balances/company-value";
        var before = (await client.GetFromJsonAsync<CompanyInventoryValueResponse>(companyPath))!;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ConstructionDbContext>();
            // Seed valid synthetic legacy master/stock rows in batches; do not benchmark seeding.
            foreach (var batch in Enumerable.Range(1, count).Chunk(500))
            {
                var materials = batch.Select(i => new Material
                {
                    Code = prefix + i.ToString("D5"), Name = prefix + i.ToString("D5"),
                    Category = "Civil", Unit = "Bag", StandardRate = 10m, ReorderLevel = 0m
                }).ToArray();
                db.Materials.AddRange(materials);
                await db.SaveChangesAsync();
                db.OpeningStockEntries.AddRange(materials.Select(m => new OpeningStockEntry
                {
                    WarehouseId = warehouse.Id, MaterialId = m.Id,
                    Quantity = 5m, UnitCost = 10m, PostedByUserId = userId
                }));
                await db.SaveChangesAsync();
                db.ChangeTracker.Clear();
            }
        }
        // Warm up once, then record five measured request/JSON-deserialization samples.
        async Task Measure<T>(string label, string path, Action<T> verify)
        {
            verify((await client.GetFromJsonAsync<T>(path))!);
            var timings = new List<double>();
            for (var i = 0; i < 5; i++)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var result = (await client.GetFromJsonAsync<T>(path))!;
                sw.Stop();
                verify(result);
                timings.Add(sw.Elapsed.TotalMilliseconds);
            }
            timings.Sort();
            Console.WriteLine(FormattableString.Invariant(
                $"SR_PERF {label}: materials={count}, samples=5, median_ms={timings[2]:F2}, max_ms={timings[^1]:F2}"));
        }
        foreach (var page in new[] { 1, count / size })
        {
            await Measure<PagedResult<MaterialResponse>>($"material_page_{page}",
                $"/api/materials?search={prefix}&page={page}&pageSize={size}", rows =>
                {
                    Assert.Equal(count, rows.Total);
                    Assert.Equal(size, rows.Items.Count);
                    Assert.Equal(prefix + ((page - 1) * size + 1).ToString("D5"), rows.Items.First().Code);
                    Assert.Equal(prefix + (page * size).ToString("D5"), rows.Items.Last().Code);
                });
            await Measure<PagedResult<SiteStockBalanceResponse>>($"warehouse_stock_page_{page}",
                $"/api/stock/balances?warehouseId={warehouse.Id}&page={page}&pageSize={size}", rows =>
                {
                    Assert.Equal(count, rows.Total);
                    Assert.Equal(size, rows.Items.Count);
                    Assert.All(rows.Items, row =>
                    {
                        Assert.Equal(5m, row.Quantity);
                        Assert.Equal(50m, row.Value);
                    });
                    Assert.Equal(size, rows.Items.Select(x => x.MaterialId).Distinct().Count());
                });
        }
        await Measure<CompanyInventoryValueResponse>("company_inventory_value", companyPath, value =>
        {
            Assert.Equal(before.SiteStockValue, value.SiteStockValue);
            Assert.Equal(before.WarehouseStockValue + count * 50m, value.WarehouseStockValue);
            Assert.Equal(before.InTransitValue, value.InTransitValue);
            Assert.Equal(before.TotalInventoryValue + count * 50m, value.TotalInventoryValue);
            Assert.Equal(before.ResolvedTransferLossValue, value.ResolvedTransferLossValue);
            Assert.Equal(before.PendingTransferCount, value.PendingTransferCount);
        });
    }

    private static async Task VerifyConcurrentStaffAdministration(HttpClient admin, WebApplicationFactory<Program> factory)
    {
        const string password = "StaffRaceTestOnly#42";
        async Task<(HttpClient Client, UserResponse User)> NewAdmin(string suffix)
        {
            var email = $"staff-race-{suffix}@srconstruction.test";
            var user = await Create<UserResponse>(admin, "/api/users", new CreateUserRequest
            {
                FullName = "Staff race administrator " + suffix, Email = email,
                Password = password, Role = UserRoles.Admin
            });
            var client = factory.CreateClient();
            var session = await CreateLogin(client, email, password);
            client.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
            return (client, user);
        }
        var first = await NewAdmin("a");
        var second = await NewAdmin("b");
        using var firstClient = first.Client;
        using var secondClient = second.Client;
        var responses = await Task.WhenAll(
            firstClient.PatchAsJsonAsync($"/api/users/{second.User.Id}/status", new StatusRequest { IsActive = false }),
            secondClient.PatchAsJsonAsync($"/api/users/{first.User.Id}/status", new StatusRequest { IsActive = false }));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(responses, x => x.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
        var users = (await admin.GetFromJsonAsync<List<UserResponse>>("/api/users"))!;
        Assert.Single(users, x => (x.Id == first.User.Id || x.Id == second.User.Id) && x.IsActive);
        var sessions = await Task.WhenAll(firstClient.GetAsync("/api/auth/me"), secondClient.GetAsync("/api/auth/me"));
        Assert.Single(sessions, x => x.StatusCode == HttpStatusCode.OK);
        Assert.Single(sessions, x => x.StatusCode == HttpStatusCode.Unauthorized);
    }

    private static async Task<LoginResponse> CreateLogin(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = email, Password = password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
    }

    private static async Task VerifyBackupRestore(HttpClient original, string connectionString)
    {
        // Opt-in is restricted to the disposable Linux CI service. Never target a live database.
        var source = new SqlConnectionStringBuilder(connectionString);
        Assert.Equal("SRConstructionCi", source.InitialCatalog);
        Assert.Equal("localhost,1433", source.DataSource);
        Assert.Equal("true", Environment.GetEnvironmentVariable("GITHUB_ACTIONS"));
        var suffix = Guid.NewGuid().ToString("N");
        var restoredName = "SRRestore_" + suffix;
        var backupPath = "/var/opt/mssql/data/" + restoredName + ".bak";
        var paths = new[]
        {
            "/api/outstanding-report/summary?type=Customer",
            "/api/outstanding-report/summary?type=Supplier",
            "/api/money-accounts/summary?type=Cash",
            "/api/money-accounts/summary?type=Bank",
            "/api/stock/balances/company-value",
            "/api/purchase-invoices?page=1&pageSize=1",
            "/api/ra-bills?page=1&pageSize=1"
        };
        async Task<System.Text.Json.Nodes.JsonNode?[]> Snapshot(HttpClient client)
        {
            var result = new List<System.Text.Json.Nodes.JsonNode?>();
            foreach (var path in paths)
            {
                using var response = await client.GetAsync(path);
                response.EnsureSuccessStatusCode();
                var snapshot = System.Text.Json.Nodes.JsonNode.Parse(await response.Content.ReadAsStringAsync());
                if (path == "/api/stock/balances/company-value")
                {
                    // The API creates a new read timestamp per request, not a persisted value.
                    // Validate the timestamp separately; compare EVERY remaining field.
                    var inventory = Assert.IsType<System.Text.Json.Nodes.JsonObject>(snapshot);
                    Assert.True(DateTimeOffset.TryParse(inventory["calculatedUtc"]?.GetValue<string>(), out var calculated));
                    Assert.NotEqual(default(DateTimeOffset), calculated);
                    Assert.True(inventory.Remove("calculatedUtc"));
                }
                result.Add(snapshot);
            }
            return result.ToArray();
        }
        var expected = await Snapshot(original);
        string Literal(string value) => "N'" + value.Replace("'", "''") + "'";
        string Identifier(string value) => "[" + value.Replace("]", "]]") + "]";
        var master = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master", Pooling = false };
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync();
        async Task Execute(string sql)
        {
            await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
            await command.ExecuteNonQueryAsync();
        }

        var moves = new List<string>();
        await using (var files = new SqlCommand(
            "SELECT name, type FROM " + Identifier(source.InitialCatalog) + ".sys.database_files ORDER BY file_id", connection))
        await using (var reader = await files.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                var type = reader.GetByte(1);
                Assert.True(type is 0 or 1);
                var destination = "/var/opt/mssql/data/" + restoredName + "_" + moves.Count + (type == 1 ? ".ldf" : ".mdf");
                moves.Add("MOVE " + Literal(reader.GetString(0)) + " TO " + Literal(destination));
            }
        }
        Assert.NotEmpty(moves);
        var restored = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = restoredName, Pooling = false };
        try
        {
            await Execute("BACKUP DATABASE " + Identifier(source.InitialCatalog) + " TO DISK = " +
                Literal(backupPath) + " WITH COPY_ONLY, CHECKSUM");
            await Execute("RESTORE VERIFYONLY FROM DISK = " + Literal(backupPath) + " WITH CHECKSUM");
            await Execute("RESTORE DATABASE " + Identifier(restoredName) + " FROM DISK = " +
                Literal(backupPath) + " WITH CHECKSUM, " + string.Join(", ", moves));
            await Execute("DBCC CHECKDB (" + Literal(restoredName) + ") WITH NO_INFOMSGS");
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = restored.ConnectionString
                    }));
                builder.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(
                    new FixedTimeProvider(new DateTimeOffset(2026, 11, 26, 11, 44, 59, TimeSpan.Zero)))));
            });
            using var client = factory.CreateClient();
            var session = await CreateLogin(client, "sqladmin@srconstruction.test", "StrongSqlTestPassword#42");
            client.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
            var actual = await Snapshot(client);
            for (var i = 0; i < paths.Length; i++)
                Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(expected[i], actual[i]), "Restore mismatch: " + paths[i]);
        }
        finally
        {
            await Execute("IF DB_ID(" + Literal(restoredName) + ") IS NOT NULL BEGIN ALTER DATABASE " +
                Identifier(restoredName) + " SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE " +
                Identifier(restoredName) + "; END");
            // The isolated CI SQL container and its backup file are discarded after the job.
        }
    }

    private static async Task VerifyIssueVoucherConcurrency(HttpClient client, int customerId)
    {
        const string route = "/api/site-material-issues/vouchers";
        var project = await Create<ProjectResponse>(client, "/api/projects", new ProjectRequest
        {
            Code = "SQL-ISSUE-RACE", Name = "Issue concurrency project", CustomerId = customerId,
            Location = "Kanpur", ManagerName = "Manager", ContractValue = 100000
        });
        var site = await Create<SiteResponse>(client, "/api/sites", new SiteRequest
        {
            ProjectId = project.Id, Code = "SQL-ISSUE-SITE", Name = "Issue race site",
            Location = "Kanpur", SupervisorName = "Supervisor", WorkStage = "Foundation"
        });
        var warehouse = await Create<WarehouseResponse>(client, "/api/warehouses", new WarehouseRequest
        {
            Code = "SQL-ISSUE-WH", Name = "Issue race warehouse", Location = "Kanpur"
        });
        async Task<MaterialResponse> NewMaterial(string suffix, decimal rate) =>
            await Create<MaterialResponse>(client, "/api/materials", new MaterialRequest
            {
                Code = "SQL-ISSUE-M-" + suffix, Name = "Issue race material " + suffix,
                Category = "Civil", Unit = "Bag", StandardRate = rate, ReorderLevel = 0
            });
        var first = await NewMaterial("1", 350);
        var second = await NewMaterial("2", 125);
        foreach (var (id, rate) in new[] { (first.Id, 350m), (second.Id, 125m) })
            await Create<OpeningStockResponse>(client, "/api/opening-stock", new OpeningStockRequest
            {
                SiteId = site.Id, MaterialId = id, Quantity = 80, UnitCost = rate
            });

        SiteMaterialIssueVoucherRequest Issue(decimal qty) => new()
        {
            SiteId = site.Id, RequestId = Guid.NewGuid(), WorkFront = "Floor 1", IssuedTo = "Foreman",
            Lines = [new() { MaterialId = first.Id, Quantity = qty }, new() { MaterialId = second.Id, Quantity = qty }]
        };
        async Task CheckStock(decimal qty)
        {
            foreach (var (id, rate) in new[] { (first.Id, 350m), (second.Id, 125m) })
            {
                var balance = await StockBalance(client, site.Id, id);
                Assert.Equal(qty, balance.Quantity);
                Assert.Equal(qty * rate, balance.Value);
            }
        }
        var requests = new[] { Issue(50), Issue(50) };
        var attempts = await Task.WhenAll(requests.Select(x => client.PostAsJsonAsync(route, x)));
        Assert.Single(attempts, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(attempts, x => x.StatusCode == HttpStatusCode.Conflict);
        var winner = Array.FindIndex(attempts, x => x.StatusCode == HttpStatusCode.Created);
        var posted = (await attempts[winner].Content.ReadFromJsonAsync<SiteMaterialIssueVoucherResponse>())!;
        Assert.Equal(2, posted.Lines.Count);
        Assert.Equal(23750m, posted.IssueCost);
        await CheckStock(30);

        // Retry the same posted voucher without deducting either material again.
        var replays = await Task.WhenAll(client.PostAsJsonAsync(route, requests[winner]),
            client.PostAsJsonAsync(route, requests[winner]));
        foreach (var replay in replays)
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.Equal(posted.Id, (await replay.Content.ReadFromJsonAsync<SiteMaterialIssueVoucherResponse>())!.Id);
        }
        await CheckStock(30);
        // A rejected second line must not deduct the valid first line.
        var invalid = Issue(5);
        invalid.Lines[1].Quantity = 31;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(route, invalid)).StatusCode);
        await CheckStock(30);

        // Issue and transfer share the same stock locks and must not oversell.
        var transfer = new MaterialTransferVoucherRequest
        {
            RequestId = Guid.NewGuid(), FromSiteId = site.Id, ToWarehouseId = warehouse.Id,
            Lines = [new() { MaterialId = first.Id, Quantity = 20 }, new() { MaterialId = second.Id, Quantity = 20 }]
        };
        var mixed = await Task.WhenAll(client.PostAsJsonAsync(route, Issue(20)),
            client.PostAsJsonAsync("/api/material-transfers/vouchers", transfer));
        Assert.Single(mixed, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(mixed, x => x.StatusCode == HttpStatusCode.Conflict);
        await CheckStock(10);
        var issueWins = mixed[0].StatusCode == HttpStatusCode.Created;
        var history = (await client.GetFromJsonAsync<PagedResult<SiteMaterialIssueVoucherResponse>>(
            route + $"?siteId={site.Id}"))!;
        Assert.Equal(issueWins ? 2 : 1, history.Total);
        Assert.All(history.Items, x => Assert.Equal(2, x.Lines.Count));
        var summary = (await client.GetFromJsonAsync<SiteIssueCostSummary>(
            $"/api/site-material-issues/summary?siteId={site.Id}"))!;
        Assert.Equal(issueWins ? 33250m : 23750m, summary.PostedIssueCost);
        Assert.Equal(issueWins ? 2 : 1, summary.VoucherCount);
        Assert.Equal(summary.VoucherCount, summary.FullyValuedVoucherCount);
        Assert.Equal(0, summary.IncompleteVoucherCount);
        foreach (var (id, rate) in new[] { (first.Id, 350m), (second.Id, 125m) })
        {
            var company = (await client.GetFromJsonAsync<CompanyInventoryValueResponse>(
                $"/api/stock/balances/company-value?materialId={id}"))!;
            Assert.Equal((issueWins ? 0 : 20) * rate, company.InTransitValue);
            Assert.Equal((issueWins ? 10 : 30) * rate, company.TotalInventoryValue);
            Assert.Equal(0m, company.ResolvedTransferLossValue);
        }
        await VerifyOpeningAndAdjustmentConcurrency(client, site.Id, warehouse.Id);
    }

    private static async Task VerifyDashboardFinancialTotals(HttpClient client)
    {
        async Task<decimal> ReadSummary(string path)
        {
            using var result = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            using var json = System.Text.Json.JsonDocument.Parse(await result.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("amount").GetDecimal();
        }

        foreach (var type in new[] { "Customer", "Supplier" })
        {
            decimal expected = 0;
            for (int page = 1;; page++)
            {
                var rows = (await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
                    $"/api/outstanding-report?type={type}&page={page}&pageSize=1"))!;
                expected += rows.Items.Sum(x => Math.Max(0m, x.Outstanding));
                if (page >= rows.Total) break;
            }
            Assert.Equal(expected, await ReadSummary($"/api/outstanding-report/summary?type={type}"));
        }
        foreach (var type in new[] { "Cash", "Bank" })
        {
            decimal expected = 0;
            for (int page = 1;; page++)
            {
                var rows = (await client.GetFromJsonAsync<PagedResult<MoneyAccountResponse>>(
                    $"/api/money-accounts?type={type}&page={page}&pageSize=1"))!;
                expected += rows.Items.Sum(x => x.Balance);
                if (page >= rows.Total) break;
            }
            Assert.Equal(expected, await ReadSummary($"/api/money-accounts/summary?type={type}"));
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/outstanding-report/summary?type=All")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/money-accounts/summary?type=99")).StatusCode);
    }

    private static async Task VerifySupplierClosingRace(HttpClient client, int customerId)
    {
        var date = new DateOnly(2026, 12, 2);
        var project = await Create<ProjectResponse>(client, "/api/projects", new ProjectRequest
        {
            Code = "SQL-SUP-CLOSE-P", Name = "Supplier closing project", CustomerId = customerId,
            Location = "Kanpur", ManagerName = "Manager", ContractValue = 1000
        });
        var site = await Create<SiteResponse>(client, "/api/sites", new SiteRequest
        {
            ProjectId = project.Id, Code = "SQL-SUP-CLOSE-S", Name = "Supplier closing site",
            Location = "Kanpur", SupervisorName = "Supervisor", WorkStage = "Final"
        });
        var supplier = await Create<SupplierResponse>(client, "/api/suppliers", new SupplierRequest
        {
            Code = "SQL-SUP-CLOSE-V", Name = "Closing supplier", City = "Kanpur"
        });
        var material = await Create<MaterialResponse>(client, "/api/materials", new MaterialRequest
        {
            Code = "SQL-SUP-CLOSE-M", Name = "Closing material", Category = "Civil", Unit = "Bag",
            StandardRate = 10, ReorderLevel = 0
        });
        var account = await Create<MoneyAccountResponse>(client, "/api/money-accounts", new MoneyAccountRequest
        {
            Code = "SQL-SUP-CLOSE-A", Name = "Supplier closing cash", Type = MoneyAccountType.Cash,
            OpeningDate = date, OpeningBalance = 100
        });
        var invoice = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices", new PurchaseInvoiceDraftRequest
        {
            SiteId = site.Id, SupplierId = supplier.Id, InvoiceNumber = "SQL-SUP-CLOSE-I", InvoiceDate = date,
            Lines = [new() { MaterialId = material.Id, Quantity = 10, UnitPrice = 10 }]
        });
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null)).StatusCode);
        await Create<SiteMaterialIssueVoucherResponse>(client, "/api/site-material-issues/vouchers", new SiteMaterialIssueVoucherRequest
        {
            SiteId = site.Id, RequestId = Guid.NewGuid(), WorkFront = "Final", IssuedTo = "Foreman",
            Lines = [new() { MaterialId = material.Id, Quantity = 10 }]
        });
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync($"/api/sites/{site.Id}/status", new { IsActive = false })).StatusCode);
        var projectPath = $"/api/projects/{project.Id}";
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync(projectPath + "/status", new { IsActive = false })).StatusCode);
        async Task<ProjectClosingCheckResponse> Check() =>
            (await client.GetFromJsonAsync<ProjectClosingCheckResponse>(projectPath + "/closing-check"))!;
        Assert.Equal(100m, (await Check()).SupplierOutstanding);
        var reason = new ProjectFinancialTransitionRequest { Reason = "SQL supplier closing race" };
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(projectPath + "/financial-close", reason)).StatusCode);
        var payment = await Create<PurchasePaymentVoucherResponse>(client, "/api/purchase-payments/vouchers", new PurchasePaymentVoucherRequest
        {
            PaymentDate = date, Method = "Cash", Reference = "SQL-SUP-CLOSE-PAY",
            Lines = [new() { PurchaseInvoiceId = invoice.Id, Amount = 100 }]
        });
        Assert.False((await Check()).CanClose);
        Assert.Equal(100m, (await Check()).UnfundedPaymentAmount);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/supplier-payment-allocations",
            new SupplierPaymentAllocationRequest { PurchasePaymentId = payment.Id, MoneyAccountId = account.Id })).StatusCode);
        Assert.True((await Check()).CanClose);
        var reversal = new SupplierPaymentReversalRequest { ReversalDate = date, Reason = "SQL supplier closing reversal", FundsRestoredConfirmed = true };
        var reversalPath = $"/api/supplier-payment-reversals/payment/{payment.Id}";
        var race = await Task.WhenAll(client.PostAsJsonAsync(projectPath + "/financial-close", reason),
            client.PostAsJsonAsync(reversalPath, reversal));
        Assert.Single(race, x => x.StatusCode == HttpStatusCode.Conflict);
        if (race[0].StatusCode == HttpStatusCode.NoContent)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(projectPath + "/financial-reopen", reason)).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(reversalPath, reversal)).StatusCode);
        }
        else Assert.Equal(HttpStatusCode.Created, race[1].StatusCode);
        Assert.Equal(100m, (await Check()).SupplierOutstanding);
        Assert.False((await Check()).CanClose);
        var restored = (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!;
        Assert.Equal(100m, restored.Balance);
    }

    private static async Task VerifyCustomerClosingReconciliation(HttpClient client)
    {
        var date = new DateOnly(2026, 12, 2);
        var customer = await Create<CustomerResponse>(client, "/api/customers", new CustomerRequest
        {
            Code = "SQL-CLOSE-C", Name = "Closing reconciliation client", Phone = "9000000089", City = "Kanpur"
        });
        var project = await Create<ProjectResponse>(client, "/api/projects", new ProjectRequest
        {
            Code = "SQL-CLOSE-P", Name = "Closing reconciliation project", CustomerId = customer.Id,
            Location = "Kanpur", ManagerName = "Manager", ContractValue = 1000
        });
        var site = await Create<SiteResponse>(client, "/api/sites", new SiteRequest
        {
            ProjectId = project.Id, Code = "SQL-CLOSE-S", Name = "Closing site",
            Location = "Kanpur", SupervisorName = "Supervisor", WorkStage = "Final"
        });
        var account = await Create<MoneyAccountResponse>(client, "/api/money-accounts", new MoneyAccountRequest
        {
            Code = "SQL-CLOSE-A", Name = "Closing reconciliation cash", Type = MoneyAccountType.Cash,
            OpeningDate = date, OpeningBalance = 0
        });
        var projectPath = $"/api/projects/{project.Id}";
        var reason = new ProjectFinancialTransitionRequest { Reason = "SQL closing reconciliation" };
        async Task<ProjectClosingCheckResponse> Check() =>
            (await client.GetFromJsonAsync<ProjectClosingCheckResponse>(projectPath + "/closing-check"))!;
        async Task Reconcile(decimal outstanding, decimal credited, decimal paid)
        {
            var sales = (await client.GetFromJsonAsync<PagedResult<RaBillResponse>>(
                $"/api/sales-history?projectId={project.Id}"))!;
            Assert.Equal(300m, sales.Items.Sum(x => x.Amount));
            Assert.Equal(credited, sales.Items.Sum(x => x.CreditedAmount));
            Assert.Equal(outstanding, sales.Items.Sum(x => x.OpenAmount ?? 0));
            var ledger = (await client.GetFromJsonAsync<PagedResult<CustomerLedgerEntryResponse>>(
                $"/api/customer-ledger?customerId={customer.Id}"))!;
            Assert.Equal(outstanding, ledger.Items.Sum(x => x.Debit - x.Credit));
            Assert.Equal(outstanding, ledger.Items.Last().Balance);
            var report = (await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
                $"/api/outstanding-report?type=Customer&search={customer.Code}"))!;
            var row = Assert.Single(report.Items);
            Assert.Equal(outstanding, row.Outstanding);
            Assert.Equal(credited, row.Adjustments);
            Assert.Equal(paid, row.Paid);
            Assert.Equal(outstanding, (await Check()).ClientOutstanding);
            var cash = (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{account.Id}"))!;
            Assert.Equal(paid, cash.Balance);
        }
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(projectPath + "/financial-close", reason)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync($"/api/sites/{site.Id}/status", new { IsActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync(projectPath + "/status", new { IsActive = false })).StatusCode);
        async Task<RaBillResponse> NewBill(string number, decimal amount) =>
            await Create<RaBillResponse>(client, "/api/ra-bills", new RaBillDraftRequest
            {
                ProjectId = project.Id, BillNumber = number, BillDate = date, PeriodStart = date, PeriodEnd = date,
                Lines = [new() { Description = "Verified work", Unit = "Nos", Quantity = 1, Rate = amount }]
            });
        var first = await NewBill("SQL-CLOSE-1", 100);
        var second = await NewBill("SQL-CLOSE-2", 200);
        Assert.Equal(2, (await Check()).PendingRaBillCount);
        foreach (var id in new[] { first.Id, second.Id })
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"/api/ra-bills/{id}/issue",
                new RaBillIssueRequest { MeasurementVerified = true, CustomerId = customer.Id })).StatusCode);
        await Reconcile(300, 0, 0);
        await Create<SalesCreditNoteResponse>(client, "/api/sales-credit-notes", new SalesCreditNoteRequest
        {
            RaBillId = first.Id, CreditNumber = "SQL-CLOSE-CR", CreditDate = date, Amount = 20, Reason = "Verified adjustment"
        });
        await Reconcile(280, 20, 0);
        CustomerReceiptVoucherRequest Receipt(string reference) => new()
        {
            MoneyAccountId = account.Id, Reference = reference, ReceiptDate = date,
            Lines = [new() { RaBillId = first.Id, Amount = 80 }, new() { RaBillId = second.Id, Amount = 200 }]
        };
        var receipt = await Create<CustomerReceiptVoucherResponse>(client, "/api/customer-receipts/vouchers", Receipt("SQL-CLOSE-R1"));
        await Reconcile(0, 20, 280);
        Assert.True((await Check()).CanClose);
        var reversal = new CustomerReceiptReversalRequest { ReversalDate = date, Reason = "SQL closing race" };
        var reversalPath = $"/api/customer-receipt-reversals/receipt/{receipt.Id}";
        var race = await Task.WhenAll(client.PostAsJsonAsync(projectPath + "/financial-close", reason),
            client.PostAsJsonAsync(reversalPath, reversal));
        Assert.Single(race, x => x.StatusCode == HttpStatusCode.Conflict);
        if (race[0].StatusCode == HttpStatusCode.NoContent)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(projectPath + "/financial-reopen", reason)).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(reversalPath, reversal)).StatusCode);
        }
        else
            Assert.Equal(HttpStatusCode.Created, race[1].StatusCode);
        await Reconcile(280, 20, 0);
        Assert.False((await Check()).CanClose);
        var final = await Create<CustomerReceiptVoucherResponse>(client, "/api/customer-receipts/vouchers", Receipt("SQL-CLOSE-R2"));
        await Reconcile(0, 20, 280);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(projectPath + "/financial-close", reason)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(
            $"/api/customer-receipt-reversals/receipt/{final.Id}", reversal)).StatusCode);
        await Reconcile(0, 20, 280);
    }

    private static async Task VerifySupplierReconciliation(HttpClient client, int siteId, int warehouseId)
    {
        var supplier = await Create<SupplierResponse>(client, "/api/suppliers", new SupplierRequest
        {
            Code = "SQL-RECON-SUP", Name = "SQL reconciliation supplier", Phone = "9000000088", City = "Kanpur"
        });
        async Task<MaterialResponse> NewMaterial(string suffix) =>
            await Create<MaterialResponse>(client, "/api/materials", new MaterialRequest
            {
                Code = "SQL-RECON-" + suffix, Name = "SQL reconciliation material " + suffix,
                Category = "Civil", Unit = "Bag", StandardRate = 10, ReorderLevel = 0
            });
        var first = await NewMaterial("A");
        var second = await NewMaterial("B");
        var invoice = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices",
            new PurchaseInvoiceDraftRequest
            {
                SiteId = siteId, SupplierId = supplier.Id, InvoiceNumber = "SQL-RECON-1",
                InvoiceDate = new DateOnly(2026, 12, 2),
                Lines = [new() { MaterialId = first.Id, Quantity = 10, UnitPrice = 10 },
                    new() { MaterialId = second.Id, Quantity = 20, UnitPrice = 10 }]
            });
        var other = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices",
            new PurchaseInvoiceDraftRequest
            {
                WarehouseId = warehouseId, SupplierId = supplier.Id, InvoiceNumber = "SQL-RECON-2",
                InvoiceDate = new DateOnly(2026, 12, 2),
                Lines = [new() { MaterialId = first.Id, Quantity = 5, UnitPrice = 10 }]
            });
        async Task Reconcile(decimal gross, decimal returned, decimal paid, decimal outstanding, int open)
        {
            var history = (await client.GetFromJsonAsync<PagedResult<PurchaseHistoryInvoiceResponse>>(
                $"/api/purchase-history/invoices?supplierId={supplier.Id}&pageSize=100"))!;
            Assert.Equal(gross, history.Items.Sum(x => x.GrossAmount));
            Assert.Equal(returned, history.Items.Sum(x => x.ReturnedAmount));
            Assert.Equal(gross - returned, history.Items.Sum(x => x.NetAmount));
            var ledger = (await client.GetFromJsonAsync<PagedResult<SupplierLedgerEntryResponse>>(
                $"/api/supplier-ledger?supplierId={supplier.Id}&pageSize=100"))!;
            Assert.Equal(outstanding, ledger.Items.Sum(x => x.Credit - x.Debit));
            if (ledger.Items.Count > 0) Assert.Equal(outstanding, ledger.Items.Last().Balance);
            var supplierReport = (await client.GetFromJsonAsync<PagedResult<SupplierOutstandingResponse>>(
                $"/api/supplier-outstanding?search={supplier.Code}"))!;
            var row = Assert.Single(supplierReport.Items);
            Assert.Equal(gross - returned, row.Invoiced);
            Assert.Equal(paid, row.Paid);
            Assert.Equal(outstanding, row.Outstanding);
            var report = (await client.GetFromJsonAsync<PagedResult<OutstandingReportResponse>>(
                $"/api/outstanding-report?type=Supplier&search={supplier.Code}"))!;
            var item = Assert.Single(report.Items);
            Assert.Equal(gross, item.Billed);
            Assert.Equal(returned, item.Adjustments);
            Assert.Equal(paid, item.Paid);
            Assert.Equal(outstanding, item.Outstanding);
            Assert.Equal(open, item.OpenDocuments);
            var invoices = await Task.WhenAll(new[] { invoice.Id, other.Id }.Select(id =>
                client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{id}")));
            Assert.Equal(outstanding, invoices.Sum(x => x!.Outstanding ?? 0));
        }
        await Reconcile(0, 0, 0, 0, 0);
        foreach (var id in new[] { invoice.Id, other.Id })
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsync($"/api/purchase-invoices/{id}/receive", null)).StatusCode);
        await Reconcile(350, 0, 0, 350, 2);
        var returned = await Create<PurchaseReturnVoucherResponse>(client, "/api/purchase-returns/vouchers",
            new PurchaseReturnVoucherRequest
            {
                PurchaseInvoiceId = invoice.Id, RequestId = Guid.NewGuid(), Reason = "SQL reconciliation return",
                Lines = invoice.Lines.Select(x => new PurchaseReturnLineRequest
                {
                    PurchaseInvoiceLineId = x.Id, Quantity = x.MaterialId == first.Id ? 2 : 3
                }).ToList()
            });
        Assert.Equal(50m, returned.Amount);
        await Reconcile(350, 50, 0, 300, 2);
        var bank = await Create<MoneyAccountResponse>(client, "/api/money-accounts", new MoneyAccountRequest
        {
            Code = "SQL-RECON-BANK", Name = "Reconciliation bank", Type = MoneyAccountType.Bank,
            BankName = "Test Bank", AccountLast4 = "5678", OpeningDate = new DateOnly(2026, 12, 2), OpeningBalance = 200
        });
        var payment = await Create<PurchasePaymentVoucherResponse>(client, "/api/purchase-payments/vouchers",
            new PurchasePaymentVoucherRequest
            {
                PaymentDate = new DateOnly(2026, 12, 2), Method = "BankTransfer", Reference = "SQL-RECON-PAY",
                Lines = [new() { PurchaseInvoiceId = invoice.Id, Amount = 100 },
                    new() { PurchaseInvoiceId = other.Id, Amount = 20 }]
            });
        Assert.Equal(120m, payment.Amount);
        await Reconcile(350, 50, 120, 180, 2);
        var funding = new SupplierPaymentAllocationRequest { PurchasePaymentId = payment.Id, MoneyAccountId = bank.Id };
        var funded = await Task.WhenAll(client.PostAsJsonAsync("/api/supplier-payment-allocations", funding),
            client.PostAsJsonAsync("/api/supplier-payment-allocations", funding));
        Assert.Single(funded, x => x.StatusCode == HttpStatusCode.Created);
        Assert.Single(funded, x => x.StatusCode == HttpStatusCode.Conflict);
        async Task CheckBank(decimal expected, decimal debit, decimal credit)
        {
            var account = (await client.GetFromJsonAsync<MoneyAccountResponse>($"/api/money-accounts/{bank.Id}"))!;
            Assert.Equal(expected, account.Balance);
            var day = (await client.GetFromJsonAsync<PagedResult<DayBookEntryResponse>>($"/api/day-book?moneyAccountId={bank.Id}"))!;
            Assert.Equal(debit, day.Items.Sum(x => x.Debit));
            Assert.Equal(credit, day.Items.Sum(x => x.Credit));
            var summary = (await client.GetFromJsonAsync<BankReconciliationSummaryResponse>(
                $"/api/bank-reconciliation/summary?bankAccountId={bank.Id}"))!;
            Assert.Equal(expected, summary.BookBalance);
        }
        await CheckBank(80, 0, 120);
        async Task MatchStatement(string reference, string direction, string kind)
        {
            var entry = await Create<BankStatementEntryResponse>(client, "/api/bank-statement-entries", new BankStatementEntryRequest
            {
                BankAccountId = bank.Id, TransactionDate = new DateOnly(2026, 12, 2),
                Reference = reference, Direction = direction, Amount = 120
            });
            var candidates = (await client.GetFromJsonAsync<List<BankBookCandidateResponse>>(
                $"/api/bank-statement-entries/{entry.Id}/candidates"))!;
            var source = Assert.Single(candidates, x => x.SourceKind == kind);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/bank-statement-entries/{entry.Id}/match",
                new BankStatementMatchRequest { SourceKind = kind, SourceId = source.SourceId })).StatusCode);
        }
        await MatchStatement("SQL-RECON-OUT", "Out", "SupplierPayment");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(
            $"/api/supplier-payment-reversals/payment/{payment.Id}", new SupplierPaymentReversalRequest
            { ReversalDate = new DateOnly(2026, 12, 2), Reason = "SQL reconciliation reversal", FundsRestoredConfirmed = true })).StatusCode);
        await Reconcile(350, 50, 0, 300, 2);
        await CheckBank(200, 120, 120);
        await MatchStatement("SQL-RECON-IN", "In", "SupplierPaymentReversal");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/bank-reconciliation/closings",
            new BankStatementClosingRequest { BankAccountId = bank.Id, ClosingDate = new DateOnly(2026, 12, 2), ClosingBalance = 200 })).StatusCode);
        var reconciled = (await client.GetFromJsonAsync<BankReconciliationSummaryResponse>(
            $"/api/bank-reconciliation/summary?bankAccountId={bank.Id}"))!;
        Assert.True(reconciled.IsReconciled);
        Assert.Equal(0m, reconciled.Difference);
        Assert.Equal(2, reconciled.MatchedEntries);
        foreach (var (materialId, siteQty, warehouseQty) in new[] { (first.Id, 8m, 5m), (second.Id, 17m, 0m) })
        {
            var site = await StockBalance(client, siteId, materialId);
            Assert.Equal(siteQty, site.Quantity);
            Assert.Equal(siteQty * 10, site.Value);
            var company = (await client.GetFromJsonAsync<CompanyInventoryValueResponse>(
                $"/api/stock/balances/company-value?materialId={materialId}"))!;
            Assert.Equal(siteQty * 10, company.SiteStockValue);
            Assert.Equal(warehouseQty * 10, company.WarehouseStockValue);
            Assert.Equal((siteQty + warehouseQty) * 10, company.TotalInventoryValue);
        }
        foreach (var route in new[] { $"/api/supplier-ledger?supplierId={supplier.Id}&", "/api/supplier-outstanding?", "/api/purchase-payments?" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(route + "page=2147483647&pageSize=100")).StatusCode);
    }

    private static async Task VerifyPurchaseStockConcurrency(HttpClient client, int siteId, int warehouseId, int supplierId)
    {
        foreach (var (locationSite, locationWarehouse, suffix) in new (int?, int?, string)[]
            { (siteId, null, "S"), (null, warehouseId, "W") })
        {
            var material = await Create<MaterialResponse>(client, "/api/materials", new MaterialRequest
            {
                Code = "SQL-PST-" + suffix, Name = "Purchase stock race " + suffix,
                Category = "Civil", Unit = "Bag", StandardRate = 10, ReorderLevel = 0
            });
            var invoice = await Create<PurchaseInvoiceResponse>(client, "/api/purchase-invoices",
                new PurchaseInvoiceDraftRequest
                {
                    SiteId = locationSite, WarehouseId = locationWarehouse, SupplierId = supplierId,
                    InvoiceNumber = "SQL-PST-" + suffix, InvoiceDate = new DateOnly(2026, 12, 2),
                    Lines = [new() { MaterialId = material.Id, Quantity = 80, UnitPrice = 10 }]
                });
            var location = locationSite.HasValue ? $"siteId={locationSite}" : $"warehouseId={locationWarehouse}";
            async Task CheckStock(decimal expected)
            {
                var balance = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
                    $"/api/stock/balances?{location}&materialId={material.Id}"))!;
                var row = Assert.Single(balance.Items);
                Assert.Equal(expected, row.Quantity);
                Assert.Equal(expected * 10m, row.Value);
            }
            var opening = new OpeningStockVoucherRequest
            {
                SiteId = locationSite, WarehouseId = locationWarehouse, RequestId = Guid.NewGuid(),
                Lines = [new() { MaterialId = material.Id, Quantity = 20, UnitCost = 10 }]
            };
            var receipt = await Task.WhenAll(
                client.PostAsync($"/api/purchase-invoices/{invoice.Id}/receive", null),
                client.PostAsJsonAsync("/api/opening-stock/vouchers", opening));
            Assert.Equal(HttpStatusCode.Created, receipt[0].StatusCode);
            Assert.True(receipt[1].StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
            var quantity = receipt[1].StatusCode == HttpStatusCode.Created ? 100m : 80m;
            await CheckStock(quantity);
            var returned = new PurchaseReturnVoucherRequest
            {
                PurchaseInvoiceId = invoice.Id, RequestId = Guid.NewGuid(), Reason = "SQL return race",
                Lines = [new() { PurchaseInvoiceLineId = Assert.Single(invoice.Lines).Id, Quantity = 60 }]
            };
            var adjustment = new StockAdjustmentVoucherRequest
            {
                SiteId = locationSite, WarehouseId = locationWarehouse, RequestId = Guid.NewGuid(), Reason = "SQL count",
                Lines = [new() { MaterialId = material.Id, BookQuantity = quantity, PhysicalQuantity = 30 }]
            };
            var results = await Task.WhenAll(
                client.PostAsJsonAsync("/api/purchase-returns/vouchers", returned),
                client.PostAsJsonAsync("/api/stock-adjustments/vouchers", adjustment));
            Assert.Single(results, x => x.StatusCode == HttpStatusCode.Created);
            Assert.Single(results, x => x.StatusCode == HttpStatusCode.Conflict);
            var returnWins = results[0].StatusCode == HttpStatusCode.Created;
            var saved = (await client.GetFromJsonAsync<PurchaseInvoiceResponse>($"/api/purchase-invoices/{invoice.Id}"))!;
            Assert.Equal(returnWins ? 600m : 0m, saved.ReturnedAmount);
            Assert.Equal(returnWins ? 200m : 800m, saved.Outstanding);
            Assert.Equal(returnWins ? 60m : 0m, Assert.Single(saved.Lines).ReturnedQuantity);
            if (returnWins)
            {
                var replay = await client.PostAsJsonAsync("/api/purchase-returns/vouchers", returned);
                Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            }
            await CheckStock(returnWins ? quantity - 60 : 30);
        }
    }

    private static async Task VerifyOpeningAndAdjustmentConcurrency(HttpClient client, int siteId, int warehouseId)
    {
        const string openingRoute = "/api/opening-stock/vouchers";
        const string adjustmentRoute = "/api/stock-adjustments/vouchers";
        foreach (var (locationSite, locationWarehouse, suffix) in new (int?, int?, string)[]
            { (siteId, null, "S"), (null, warehouseId, "W") })
        {
            async Task<MaterialResponse> NewMaterial(string number) =>
                await Create<MaterialResponse>(client, "/api/materials", new MaterialRequest
                {
                    Code = "SQL-OA-" + suffix + number, Name = "Opening adjustment race " + suffix + number,
                    Category = "Civil", Unit = "Bag", StandardRate = 10, ReorderLevel = 0
                });
            var first = await NewMaterial("1");
            var second = await NewMaterial("2");
            OpeningStockVoucherRequest Opening() => new()
            {
                SiteId = locationSite, WarehouseId = locationWarehouse, RequestId = Guid.NewGuid(),
                Lines = [new() { MaterialId = first.Id, Quantity = 80, UnitCost = 10 },
                    new() { MaterialId = second.Id, Quantity = 80, UnitCost = 10 }]
            };
            StockAdjustmentVoucherRequest Adjustment(decimal book, decimal physical) => new()
            {
                SiteId = locationSite, WarehouseId = locationWarehouse, RequestId = Guid.NewGuid(), Reason = "SQL count",
                Lines = [new() { MaterialId = first.Id, BookQuantity = book, PhysicalQuantity = physical },
                    new() { MaterialId = second.Id, BookQuantity = book, PhysicalQuantity = physical }]
            };
            async Task CheckQuantity(decimal expected)
            {
                var location = locationSite.HasValue ? $"siteId={locationSite}" : $"warehouseId={locationWarehouse}";
                foreach (var id in new[] { first.Id, second.Id })
                {
                    var balances = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
                        $"/api/stock/balances?{location}&materialId={id}"))!;
                    Assert.Equal(expected, Assert.Single(balances.Items).Quantity);
                }
            }
            var openings = new[] { Opening(), Opening() };
            var posted = await Task.WhenAll(openings.Select(x => client.PostAsJsonAsync(openingRoute, x)));
            Assert.Single(posted, x => x.StatusCode == HttpStatusCode.Created);
            Assert.Single(posted, x => x.StatusCode == HttpStatusCode.Conflict);
            var winner = Array.FindIndex(posted, x => x.StatusCode == HttpStatusCode.Created);
            var opening = (await posted[winner].Content.ReadFromJsonAsync<OpeningStockVoucherResponse>())!;
            Assert.Equal(2, opening.Lines.Count);
            Assert.Equal(1600m, opening.Value);
            var openingReplay = await client.PostAsJsonAsync(openingRoute, openings[winner]);
            Assert.Equal(HttpStatusCode.OK, openingReplay.StatusCode);
            Assert.Equal(opening.Id, (await openingReplay.Content.ReadFromJsonAsync<OpeningStockVoucherResponse>())!.Id);
            await CheckQuantity(80);

            var adjustments = new[] { Adjustment(80, 60), Adjustment(80, 60) };
            // Distinct request IDs must not post the same physical count twice.
            var counted = await Task.WhenAll(adjustments.Select(x => client.PostAsJsonAsync(adjustmentRoute, x)));
            Assert.Single(counted, x => x.StatusCode == HttpStatusCode.Created);
            Assert.Single(counted, x => x.StatusCode == HttpStatusCode.Conflict);
            winner = Array.FindIndex(counted, x => x.StatusCode == HttpStatusCode.Created);
            var adjustment = (await counted[winner].Content.ReadFromJsonAsync<StockAdjustmentVoucherResponse>())!;
            Assert.Equal(2, adjustment.Lines.Count);
            var replays = await Task.WhenAll(client.PostAsJsonAsync(adjustmentRoute, adjustments[winner]),
                client.PostAsJsonAsync(adjustmentRoute, adjustments[winner]));
            foreach (var replay in replays)
            {
                Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
                Assert.Equal(adjustment.Id, (await replay.Content.ReadFromJsonAsync<StockAdjustmentVoucherResponse>())!.Id);
            }
            await CheckQuantity(60);
            var stale = Adjustment(60, 50);
            stale.Lines[1].BookQuantity = 80;
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(adjustmentRoute, stale)).StatusCode);
            await CheckQuantity(60);
        }
    }

    private static async Task VerifyTransferConcurrency(HttpClient client, int customerId)
    {
        const string route = "/api/material-transfers";
        var project = await Create<ProjectResponse>(client, "/api/projects", new ProjectRequest
        {
            Code = "SQL-TR-RACE", Name = "Transfer concurrency project", CustomerId = customerId,
            Location = "Kanpur", ManagerName = "Manager", ContractValue = 100000
        });
        async Task<SiteResponse> NewSite(string suffix) => await Create<SiteResponse>(client, "/api/sites",
            new SiteRequest { ProjectId = project.Id, Code = "SQL-TR-S-" + suffix, Name = "Transfer site " + suffix,
                Location = "Kanpur", SupervisorName = "Supervisor", WorkStage = "Foundation" });
        async Task<WarehouseResponse> NewWarehouse(string suffix) => await Create<WarehouseResponse>(client, "/api/warehouses",
            new WarehouseRequest { Code = "SQL-TR-W-" + suffix, Name = "Transfer warehouse " + suffix, Location = "Kanpur" });
        var sourceSite = await NewSite("A");
        var targetSite = await NewSite("B");
        var sourceWarehouse = await NewWarehouse("A");
        var targetWarehouse = await NewWarehouse("B");

        foreach (var (fromWarehouse, toWarehouse) in new[] { (false, false), (false, true), (true, false), (true, true) })
        {
            var suffix = (fromWarehouse ? "W" : "S") + (toWarehouse ? "W" : "S");
            var from = fromWarehouse ? $"warehouseId={sourceWarehouse.Id}" : $"siteId={sourceSite.Id}";
            var to = toWarehouse ? $"warehouseId={targetWarehouse.Id}" : $"siteId={targetSite.Id}";
            var first = await Create<MaterialResponse>(client, "/api/materials", new MaterialRequest
            {
                Code = "SQL-TR-M-" + suffix + "-1", Name = "Race material " + suffix + " first",
                Category = "Civil", Unit = "Bag", StandardRate = 350, ReorderLevel = 0
            });
            var second = await Create<MaterialResponse>(client, "/api/materials", new MaterialRequest
            {
                Code = "SQL-TR-M-" + suffix + "-2", Name = "Race material " + suffix + " second",
                Category = "Civil", Unit = "Bag", StandardRate = 125, ReorderLevel = 0
            });
            foreach (var (id, rate) in new[] { (first.Id, 350m), (second.Id, 125m) })
                await Create<OpeningStockResponse>(client, "/api/opening-stock", new OpeningStockRequest
                {
                    SiteId = fromWarehouse ? null : sourceSite.Id, WarehouseId = fromWarehouse ? sourceWarehouse.Id : null,
                    MaterialId = id, Quantity = 80, UnitCost = rate
                });
            MaterialTransferVoucherRequest DispatchRequest() => new()
            {
                RequestId = Guid.NewGuid(), FromSiteId = fromWarehouse ? null : sourceSite.Id,
                FromWarehouseId = fromWarehouse ? sourceWarehouse.Id : null,
                ToSiteId = toWarehouse ? null : targetSite.Id, ToWarehouseId = toWarehouse ? targetWarehouse.Id : null,
                Lines = [new() { MaterialId = first.Id, Quantity = 50 }, new() { MaterialId = second.Id, Quantity = 50 }]
            };
            async Task CheckBalance(int id, string location, decimal qty, decimal rate)
            {
                var page = (await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
                    $"/api/stock/balances?{location}&materialId={id}"))!;
                Assert.Equal(qty, page.Items.Sum(x => x.Quantity));
                Assert.Equal(qty * rate, page.Items.Sum(x => x.Value));
            }
            async Task CheckCompany(int id, decimal rate, decimal transit, decimal loss)
            {
                var company = (await client.GetFromJsonAsync<CompanyInventoryValueResponse>(
                    $"/api/stock/balances/company-value?materialId={id}"))!;
                Assert.Equal(transit * rate, company.InTransitValue);
                Assert.Equal(loss * rate, company.ResolvedTransferLossValue);
                Assert.Equal((80 - loss) * rate, company.TotalInventoryValue);
                Assert.Equal(transit > 0 ? 1 : 0, company.PendingTransferCount);
            }
            // Distinct requests compete for the same two materials: one complete voucher or none.
            var requests = new[] { DispatchRequest(), DispatchRequest() };
            var dispatches = await Task.WhenAll(requests.Select(x => client.PostAsJsonAsync(route + "/vouchers", x)));
            Assert.Single(dispatches, x => x.StatusCode == HttpStatusCode.Created);
            Assert.Single(dispatches, x => x.StatusCode == HttpStatusCode.Conflict);
            var winner = Array.FindIndex(dispatches, x => x.StatusCode == HttpStatusCode.Created);
            var voucher = (await dispatches[winner].Content.ReadFromJsonAsync<MaterialTransferVoucherResponse>())!;
            Assert.Equal(2, voucher.Lines.Count);
            var replay = await client.PostAsJsonAsync(route + "/vouchers", requests[winner]);
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.Equal(voucher.Id, (await replay.Content.ReadFromJsonAsync<MaterialTransferVoucherResponse>())!.Id);
            foreach (var (id, rate) in new[] { (first.Id, 350m), (second.Id, 125m) })
            {
                await CheckBalance(id, from, 30, rate);
                await CheckBalance(id, to, 0, rate);
                await CheckCompany(id, rate, 50, 0);
            }
            var line1 = voucher.Lines.Single(x => x.MaterialId == first.Id);
            var line2 = voucher.Lines.Single(x => x.MaterialId == second.Id);
            var receiptPath = route + $"/vouchers/{voucher.Id}/receive";
            var partial = new MaterialTransferVoucherReceiptRequest
            {
                Lines = [new() { TransferId = line1.Id, RequestId = Guid.NewGuid(), Quantity = 15 },
                    new() { TransferId = line2.Id, RequestId = Guid.NewGuid(), Quantity = 15 }]
            };
            // Same request replayed concurrently must create exactly one event per line.
            var partials = await Task.WhenAll(client.PostAsJsonAsync(receiptPath, partial),
                client.PostAsJsonAsync(receiptPath, partial));
            Assert.All(partials, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode));
            var current = (await client.GetFromJsonAsync<MaterialTransferVoucherResponse>(route + $"/vouchers/{voucher.Id}"))!;
            Assert.All(current.Lines, x =>
            {
                Assert.Equal(35m, x.RemainingQuantity);
                Assert.Equal(15m, x.ReceivedQuantity);
                Assert.Single(x.Events);
            });
            await CheckCompany(first.Id, 350, 35, 0);
            await CheckCompany(second.Id, 125, 35, 0);

            async Task<HttpResponseMessage> Loss(decimal quantity, string kind) =>
                await client.PostAsJsonAsync(route + $"/{line1.Id}/resolve-loss", new MaterialTransferLossRequest
                { RequestId = Guid.NewGuid(), Quantity = quantity, Kind = kind, Remarks = "Verified transit discrepancy" });
            Assert.Equal(HttpStatusCode.OK, (await Loss(2, "Shortage")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Loss(3, "Damage")).StatusCode);
            await CheckCompany(first.Id, 350, 30, 5);

            // Receipt and loss compete for all remaining units of the first line.
            var finalReceipt = new MaterialTransferReceiptRequest { RequestId = Guid.NewGuid(), Quantity = 30 };
            var competing = await Task.WhenAll(client.PostAsJsonAsync(route + $"/{line1.Id}/receive", finalReceipt),
                Loss(30, "Shortage"));
            Assert.Single(competing, x => x.StatusCode == HttpStatusCode.OK);
            Assert.Single(competing, x => x.StatusCode == HttpStatusCode.Conflict);
            var received = competing[0].StatusCode == HttpStatusCode.OK ? 45m : 15m;
            var lost = 50 - received;
            // An incoming receipt and a stale physical count share the destination stock lock.
            var count = new StockAdjustmentVoucherRequest
            {
                SiteId = toWarehouse ? null : targetSite.Id, WarehouseId = toWarehouse ? targetWarehouse.Id : null,
                RequestId = Guid.NewGuid(), Reason = "SQL competing transfer count",
                Lines = [new() { MaterialId = second.Id, BookQuantity = 15, PhysicalQuantity = 10 }]
            };
            var incoming = new MaterialTransferReceiptRequest { RequestId = Guid.NewGuid(), Quantity = 35 };
            var mixed = await Task.WhenAll(client.PostAsJsonAsync(route + $"/{line2.Id}/receive", incoming),
                client.PostAsJsonAsync("/api/stock-adjustments/vouchers", count));
            Assert.Equal(HttpStatusCode.OK, mixed[0].StatusCode);
            Assert.True(mixed[1].StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
            var countWins = mixed[1].StatusCode == HttpStatusCode.Created;
            // Restore the counted difference to keep the remaining conservation assertions unchanged.
            if (countWins)
            {
                await CheckBalance(second.Id, to, 45, 125);
                count.RequestId = Guid.NewGuid();
                count.Lines[0].BookQuantity = 45;
                count.Lines[0].PhysicalQuantity = 50;
                Assert.Equal(HttpStatusCode.Created,
                    (await client.PostAsJsonAsync("/api/stock-adjustments/vouchers", count)).StatusCode);
            }

            current = (await client.GetFromJsonAsync<MaterialTransferVoucherResponse>(route + $"/vouchers/{voucher.Id}"))!;
            Assert.All(current.Lines, x =>
            {
                Assert.Equal(0m, x.RemainingQuantity);
                Assert.Equal(0m, x.RemainingValue);
                Assert.Equal(x.Quantity, x.ReceivedQuantity + x.LostQuantity);
                Assert.Equal(x.Value, x.Events.Sum(e => e.Value));
            });
            var settled = current.Lines.Single(x => x.MaterialId == first.Id);
            Assert.Equal(received, settled.ReceivedQuantity);
            Assert.Equal(lost, settled.LostQuantity);
            Assert.Equal(4, settled.Events.Count);
            Assert.Equal(2, current.Lines.Single(x => x.MaterialId == second.Id).Events.Count);
            await CheckBalance(first.Id, from, 30, 350);
            await CheckBalance(first.Id, to, received, 350);
            await CheckBalance(second.Id, from, 30, 125);
            await CheckBalance(second.Id, to, 50, 125);
            await CheckCompany(first.Id, 350, 0, lost);
            await CheckCompany(second.Id, 125, 0, 0);
            var register = (await client.GetFromJsonAsync<PagedResult<MaterialTransferRegisterResponse>>(
                route + $"/register?search=MV-{voucher.Id:D6}&materialId={first.Id}&pending=false"))!;
            var row = Assert.Single(register.Items);
            Assert.Equal("Resolved", row.Status);
            Assert.Equal(2, row.LineCount);
            Assert.Equal(0m, row.RemainingValue);
            Assert.Equal(50 * 350m + 50 * 125m, row.Value);
            Assert.Equal(lost * 350m, row.LossValue);
            Assert.Equal(received * 350m + 50 * 125m, row.ReceivedValue);
            Assert.Equal(row.Value, row.ReceivedValue + row.LossValue);
        }
    }

    private static async Task<T> Create<T>(
        HttpClient client, string route, object request)
    {
        var response = await client.PostAsJsonAsync(route, request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<SiteStockBalanceResponse> StockBalance(
        HttpClient client, int siteId, int materialId)
    {
        var page = await client.GetFromJsonAsync<PagedResult<SiteStockBalanceResponse>>(
            $"/api/stock/balances?siteId={siteId}&materialId={materialId}");
        Assert.NotNull(page);
        return Assert.Single(page.Items);
    }

    private static async Task WaitForSqlServer(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master",
            ConnectTimeout = 3
        };

        for (var attempt = 0; attempt < 40; attempt++)
        {
            try
            {
                await using var connection = new SqlConnection(builder.ConnectionString);
                await connection.OpenAsync();
                return;
            }
            catch (SqlException) when (attempt < 39)
            {
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }
}
