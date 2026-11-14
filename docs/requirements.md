# SR Construction — requirements baseline v1

**Business:** Building construction company. **Repository:** `sr_construction` (monorepo).  
**Stack:** Bootstrap frontend + ASP.NET Core 10 Web API + EF Core + SQL Server.  
**IDs:** Numeric auto-increment application IDs only, no UUID/GUID entity IDs.

## Confirmed user-requested features (20)

| Module | ID | Requirement |
| --- | --- | --- |
| Inventory | INV-01 | Product / Item Master |
| Inventory | INV-02 | Opening Stock |
| Inventory | INV-03 | Stock Adjustment |
| Inventory | INV-04 | Stock Valuation |
| Purchase | PUR-01 | Supplier Management |
| Purchase | PUR-02 | Purchase Invoice |
| Purchase | PUR-03 | Purchase Return |
| Purchase | PUR-04 | Purchase Payment |
| Purchase | PUR-05 | Supplier Outstanding |
| Purchase | PUR-06 | Purchase History |
| Sales | SAL-01 | Customer Management |
| Sales | SAL-02 | Sales Invoice |
| Sales | SAL-03 | Sales Return |
| Sales | SAL-04 | Sales History |
| Accounts | ACC-01 | Cash Account |
| Accounts | ACC-02 | Bank Account |
| Accounts | ACC-03 | Customer Ledger |
| Accounts | ACC-04 | Supplier Ledger |
| Accounts | ACC-05 | Day Book |
| Accounts | ACC-06 | Outstanding Report |

The Bootstrap frontend additionally has **Projects, Construction Sites and Site Material Issues** plus Overview: 24 screens in total. Use site-wise material tracking, not retail POS stock.

## Confirmed design and implementation rules

- Preserve the approved professional enterprise Bootstrap UI.
- Build inside a single monorepo, using one ASP.NET Core API and SQL Server (no microservices).
- Reuse *patterns* from previous repositories, not entire legacy modules: CBK opening stock/adjustments, RetailDesk purchase/supplier ledger, Kaifac valuation, BusinessFlow partial payments/credit notes, erpgo accounting principles.
- Keep field contracts aligned with the current frontend. Refer to `docs/frontend-api-contract.md`.
- Use numeric `IDENTITY(1,1)` IDs, integer FKs, validation, authorization, and automated tests.
- Preview records in `assets/data.js` are **not** actual business data, should not be seeded as live financial transactions.

## Proposed construction-specific business workflow

Project → Site → Material master → Opening stock or material receipt → Site material issue / adjustment → Stock valuation. Purchases flow through supplier invoices, returns, payments, and outstanding; customer construction bills through RA bills/credit notes/receipts; accounts from posted cash/bank/ledger entries.

**To confirm before implementing posting:** contractor billing structure (RA measurement / retention / advances), GST/TDS, PO/GRN, unit conversions, site-to-site transfers, subcontractors, inventory costing, wastage policy and approval roles. These are suggestions, **not approved requirements** yet.

## Current build status

Project, Site, Material and Supplier Master backends exist. Staff authentication and role authorization exist in backend code and are being CI-verified. No stock/purchase/RA/account posting APIs are complete. Current frontend displays preview data and is not yet wired to authenticated live APIs.

Requirements should be updated **with user approval** if scope or rules change, and implementation should be feature-by-feature with contract tests.
