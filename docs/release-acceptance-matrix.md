# SR Construction — Release acceptance matrix

Baseline verified: `6e5460e` (development, 2 December 2026). Runtime baseline: `5955389`; subsequent changes are tests/documentation only.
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
| Candidate build, tests, EF snapshot | PASS — 6e5460e | Backend CI success |
| Real SQL Server transaction and closure races | PASS — 6e5460e | SQL integration success including supplier closure and concurrent administrator test |
| Backup and restore | PASS in isolated CI — 6e5460e | Disposable SQL backup with checksum, VERIFYONLY, actual restore, CHECKDB, restored login and report comparison |
| Browser and mobile | PASS on runtime baseline 5955389; manual acceptance pending | Browser E2E success; manual device checks for remaining screens |
| Large database performance | Stock and financial read baseline PASS; production load and query plans pending | Actual timing, query plans and representative record volumes; source query-count reductions alone are not benchmarks |
| Code cleanup | Partial | Review references and regression evidence before deleting code; no speculative bulk removal |
| Windows IIS / HTTPS / real backup | Pending | Target-environment checklist in iis-deployment.md |
| Owner acceptance | Pending | Confirm actual workflows and approved licence duration; existing expiry 30 December 2026 18:00 IST |

The backup regression runs only on the explicitly opted-in disposable GitHub Actions SQL Server, not on a customer's server. Production recovery and Windows/IIS sign-off are separate mandatory checks. No schema or business rule changes are made by this acceptance batch.

## Follow-up: backup assertion and performance baseline

The first restore run ([381e54c](https://github.com/dharmendra1031/sr_construction/actions/runs/46848460895)) reached restored login and financial summaries, but the stock JSON comparison included `calculatedUtc`, which is generated independently for each read. The correction validates that timestamp and compares all other stock fields unchanged. Corrected restore test passed on `38f8db5` and again on `6e5460e`.

The isolated SQL CI suite now also seeds 10,000 synthetic material masters and warehouse stock positions after restore acceptance, checks first/last pages and reconciles the additional ₹500,000 of stock value. It records five warm request timings per endpoint (median and maximum) with `SR_PERF` log lines. This is a baseline, not an SLA or production hardware benchmark; Financial-history read measurements are recorded below; concurrent user load and query execution plans are still pending.

## Large financial history benchmark

After the isolated restore and stock acceptance tests, seed 10,000 received purchase invoices, 10,000 issued RA bills, 10,000 partial supplier payments with funding allocations and 10,000 partial customer receipts. One synthetic supplier and customer deliberately concentrate history; all records use existing entity graphs. Test first/last register and ledger pages, voucher grouping for single-line vouchers, Day Book, outstanding, bank balance and Dashboard totals. Expected added customer receivable ₹4,000,000, supplier payable ₹2,000,000, bank balance ₹3,001,000 including ₹1,000 opening. Five measured warm reads per endpoint, reported as `SR_FIN_PERF`. Seed data is test-only and bypasses posting APIs; existing transactional integration tests cover posting rules separately. Concurrent workload, mixed reversal history at this volume and production hardware are not benchmarked. Results: PASS — [6e5460e SQL CI](https://github.com/dharmendra1031/sr_construction/actions/runs/46852057770).

### Measured acceptance evidence — 2 December 2026

[Backend and real SQL integration PASS](https://github.com/dharmendra1031/sr_construction/actions/runs/46852057770) · [Runtime baseline Browser E2E PASS, including numeric mouse wheel regression](https://github.com/dharmendra1031/sr_construction/actions/runs/46849390417).

| API case | Median ms | Max ms |
|---|---:|---:|
| Purchase first page | 22.04 | 22.39 |
| Purchase last page | 124.14 | 135.16 |
| RA bill first page | 22.47 | 24.95 |
| RA bill last page | 81.67 | 103.27 |
| Customer receipt first page | 43.78 | 54.46 |
| Customer receipt last page | 53.17 | 60.54 |
| Supplier payment first page | 67.96 | 83.29 |
| Supplier payment last page | 137.83 | 145.73 |
| Customer ledger first page | 317.60 | 350.72 |
| Customer ledger last page | 313.18 | 344.33 |
| Supplier ledger first page | 378.89 | 409.05 |
| Supplier ledger last page | 384.79 | 393.26 |
| Day book first page | 348.33 | 387.75 |
| Day book last page | 361.76 | 370.91 |
| Customer outstanding | 195.87 | 221.35 |
| Supplier outstanding | 384.82 | 392.09 |
| Dashboard customer | 193.62 | 197.58 |
| Dashboard supplier | 343.27 | 359.37 |
| Dashboard bank | 44.03 | 46.43 |
| Bank balance | 42.28 | 43.42 |

All financial assertions passed: sales 10,000,000; receipts 6,000,000; receivable 4,000,000; purchases 5,000,000; payments 3,000,000; payable 2,000,000; fixture bank balance 3,001,000 INR. All 20 median readings are below 400 ms; maximum observed 409.05 ms. These are five warm API reads per case, not p95 latency or concurrent-user capacity. The same run's stock median readings span 40.26–63.90 ms. No agreed latency SLA exists. Do not rewrite ledger calculation or add schema solely to improve these timings; retain the full-history materialization risk for larger/concurrent workload evaluation. This is a measured baseline, not production load acceptance. Remaining manual UI, code cleanup, actual IIS deployment/HTTPS/customer database restore and owner acceptance are still open. Release decision remains NO-GO.
