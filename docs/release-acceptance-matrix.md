# SR Construction — Release acceptance matrix

Baseline reviewed: `b5499f5` (development, 2 December 2026).
Scope: [frozen requirements](final-scope.md). No additional business features.
Decision: **NO-GO until release gates below pass on the candidate SHA and the target environment.**

## Existing feature mapping

Evidence is a mapping of implemented screens to the applicable automated suites, not individual test sign-off on the candidate. Prior green CI: [1428040 backend](https://github.com/dharmendra1031/sr_construction/actions/runs/46847231314), [1428040 browser](https://github.com/dharmendra1031/sr_construction/actions/runs/46847231223). [fca9206 backend](https://github.com/dharmendra1031/sr_construction/actions/runs/46847692662) passed; the newer purchase-closing candidate was still running when this matrix was prepared.

| # | Frozen requirement | Existing path / acceptance check | Evidence suite |
|---:|---|---|---|
| 1 | Material master | Group, subgroup, category, UOM, uniqueness, inactive master protection | MaterialCatalogApiTests, MastersApiTests, SQL, browser |
| 2 | Opening stock | Site/warehouse voucher, duplicate protection, quantity/value | OpeningStockApiTests, WarehouseApiTests, SQL, browser |
| 3 | Stock adjustment | Book vs physical count, stale count, voucher atomicity | StockMovementsApiTests, SQL, browser |
| 4 | Stock valuation | Site/warehouse/in-transit reconciliation, costed issues | StockMovementsApiTests, WarehouseApiTests, SQL, browser |
| 5 | Supplier | CRUD, status, unique mobile, payable linkage | SupplierApiTests, SQL, browser |
| 6 | Purchase invoice | Draft, edit/cancel, receive once, site/warehouse, invoice value | PurchaseInvoiceApiTests, SQL, browser |
| 7 | Purchase return | Multi-line voucher, stock and outstanding constraints | PurchaseInvoiceApiTests, SQL, browser |
| 8 | Purchase payment | Multi-invoice allocation, funding, reversal, duplicate rejection | PaymentPostingApiTests, SQL, browser |
| 9 | Supplier outstanding | Received less returns, deductions and paid | PaymentPostingApiTests, SQL, browser |
| 10 | Purchase history | Invoice grouping, net amount, filters | PurchaseInvoiceApiTests, SQL, browser |
| 11 | Customer | Client linkage, master validation, status | CustomerApiTests, ProjectClientLinkApiTests, SQL, browser |
| 12 | Sales invoice | RA draft, issue to linked client, immutable amounts, receipts | RaBillApiTests, PaymentPostingApiTests, SQL, browser |
| 13 | Sales return | Credit note, unpaid cap, no inventory movement | SalesCreditNotesApiTests, SQL, browser |
| 14 | Sales history | Issued bill, credits, receipts and outstanding | RaBillApiTests, SalesCreditNotesApiTests, SQL, browser |
| 15 | Cash account | Opening, current book balance, funded entries | MoneyAccountApiTests, SQL, browser |
| 16 | Bank account | Opening, book balance, transfer, funding | MoneyAccountApiTests, BankReconciliationApiTests, SQL, browser |
| 17 | Customer ledger | Issue, credit, receipt, reversal and balance | PaymentPostingApiTests, SQL, browser |
| 18 | Supplier ledger | Receipt, return, payment, reversal, deduction | PaymentPostingApiTests, SQL, browser |
| 19 | Day book | Inflow/outflow, funding, transfers and reversals | MoneyAccountApiTests, SQL, browser |
| 20 | Outstanding report | Customer/supplier totals match ledgers and dashboard | PaymentPostingApiTests, SQL, browser |

Supporting existing workflows: project/site and financial closure, warehouse, material transfer, issue vouchers, staff administration, dashboard, CSV export, and responsive navigation. Tax and bank reconciliation UI stay hidden under the frozen scope. No standalone profit/loss, payroll, PO/GRN or hardware licensing expansion.

## Release gates

| Gate | State when recorded | Required evidence |
|---|---|---|
| Candidate build, tests, EF snapshot | Pending latest SHA | Backend CI success |
| Real SQL Server transaction and closure races | Pending latest SHA | SQL integration success including supplier closure and concurrent administrator test |
| Backup and restore | CI test added; execution pending | Disposable SQL backup with checksum, VERIFYONLY, actual restore, CHECKDB, restored login and report comparison |
| Browser and mobile | Prior green, latest pending | Browser E2E success; manual device checks for remaining screens |
| Large database performance | Pending | Actual timing, query plans and representative record volumes; source query-count reductions alone are not benchmarks |
| Code cleanup | Partial | Review references and regression evidence before deleting code; no speculative bulk removal |
| Windows IIS / HTTPS / real backup | Pending | Target-environment checklist in iis-deployment.md |
| Owner acceptance | Pending | Confirm actual workflows and approved licence duration; existing expiry 30 December 2026 18:00 IST |

The backup regression runs only on the explicitly opted-in disposable GitHub Actions SQL Server, not on a customer's server. Production recovery and Windows/IIS sign-off are separate mandatory checks. No schema or business rule changes are made by this acceptance batch.

## Follow-up: backup assertion and performance baseline

The first restore run ([381e54c](https://github.com/dharmendra1031/sr_construction/actions/runs/46848460895)) reached restored login and financial summaries, but the stock JSON comparison included `calculatedUtc`, which is generated independently for each read. The correction validates that timestamp and compares all other stock fields unchanged. A full successful rerun remains mandatory.

The isolated SQL CI suite now also seeds 10,000 synthetic material masters and warehouse stock positions after restore acceptance, checks first/last pages and reconciles the additional ₹500,000 of stock value. It records five warm request timings per endpoint (median and maximum) with `SR_PERF` log lines. This is a baseline, not an SLA or production hardware benchmark; financial-history volume, concurrent user load and query execution plans are still pending.

## Large financial history benchmark

After the isolated restore and stock acceptance tests, seed 10,000 received purchase invoices, 10,000 issued RA bills, 10,000 partial supplier payments with funding allocations and 10,000 partial customer receipts. One synthetic supplier and customer deliberately concentrate history; all records use existing entity graphs. Test first/last register and ledger pages, voucher grouping for single-line vouchers, Day Book, outstanding, bank balance and Dashboard totals. Expected added customer receivable ₹4,000,000, supplier payable ₹2,000,000, bank balance ₹3,001,000 including ₹1,000 opening. Five measured warm reads per endpoint, reported as `SR_FIN_PERF`. Seed data is test-only and bypasses posting APIs; existing transactional integration tests cover posting rules separately. Concurrent workload, mixed reversal history at this volume and production hardware are not benchmarked. Results pending CI.
