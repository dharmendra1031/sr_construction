# SR Construction — Final Scope (Frozen)

**Approved:** 18 November 2026  
**Branch for implementation:** `development` only. `main` stays unchanged.

This is the **complete and final feature list**. Do not add more modules, screens or features. Implement missing behavior and fix bugs only inside these 20 requirements. The 20 feature numbers are requirement labels, not database IDs.

| Group | No. | Feature |
| --- | ---: | --- |
| Inventory | 1 | Product / Item Master |
| Inventory | 2 | Opening Stock |
| Inventory | 3 | Stock Adjustment |
| Inventory | 4 | Stock Valuation |
| Purchase | 5 | Supplier Management |
| Purchase | 6 | Purchase Invoice |
| Purchase | 7 | Purchase Return |
| Purchase | 8 | Purchase Payment |
| Purchase | 9 | Supplier Outstanding |
| Purchase | 10 | Purchase History |
| Sales | 11 | Customer Management |
| Sales | 12 | Sales Invoice |
| Sales | 13 | Sales Return |
| Sales | 14 | Sales History |
| Accounts | 15 | Cash Account |
| Accounts | 16 | Bank Account |
| Accounts | 17 | Customer Ledger |
| Accounts | 18 | Supplier Ledger |
| Accounts | 19 | Day Book |
| Accounts | 20 | Outstanding Report |

## Approved extension to Material / Item Master — 19 November 2026

The user explicitly approved **Group Master, Subgroup Master, Category Master and Unit Master**
as supporting configuration under the existing Inventory Item Master requirement.
These controls are embedded in the existing Material / Item Master screen,
not separate business modules or additional requirements in the original 20-feature list.
A single parent-linked classification table supports Group → Subgroup → Category;
a separate UOM table supports Unit Master. No unit conversions are approved.

Existing material category/unit text and stock history remain intact. New material
UI uses validated numeric classification and UOM references; nullable keys preserve legacy
records until individually classified. Category/UOM creation is Admin/ProjectManager only;
StoreKeeper can assign active classifications/units when creating materials.

## Completion rules

- **Priority:** Finish Sales Invoice and Sales Return using the existing RA Bill, issue, sales credit note and customer-receipt workflows; do not build a parallel generic POS/sales stack.
- For the other 18 requirements: fix only validation, calculations, permissions, data integrity, workflow gaps and regressions necessary to complete **these existing features**.
- Existing related tax/reconciliation code may be corrected where it affects the listed workflows. **No new independent features or modules**, including PO/GRN, subcontractors, BOQ modules, new dashboards, or extra accounting products, are approved.
- All application record IDs and foreign keys remain **numeric SQL identity / auto-increment integers**, not UUIDs/GUIDs.
- Keep code and Bootstrap UI small, clear and maintainable. Modify the existing paths instead of duplicating models, APIs, workflows, or large CSS.
- Protect previously posted data: no silent retroactive amount changes, duplicate posting, tax/legal assumptions or hidden cash/bank movements.
- A feature is complete only after its actual frontend and backend paths, SQL Server migrations, calculations, permissions and relevant Chromium E2E regression tests pass.
- Work and commit to `development` only; verify CI and do not modify `main`.

## In-progress acceptance focus

- **12 Sales Invoice:** An issued RA Bill is the construction sales invoice. Confirm the correct customer, unique invoice reference, immutable issued amounts and clearly separated original tax snapshot, receipts, credits and outstanding. The existing UI must support the end-to-end sales invoice path without a duplicate invoice table.
- **13 Sales Return:** For construction sales, the existing sales credit note is the return/credit adjustment mechanism. It must clearly reverse part of an issued bill, prevent more credit than the unpaid balance, show the correction in sales history/customer ledger/outstanding and keep taxes, if posted, as separately verified adjustments. No stock receipt is implied by a construction-service credit note.

The frozen scope prevails over older phase notes in `docs/requirements.md` and historical descriptions in the README, which may describe earlier incomplete snapshots.

## Feature freeze — 29 November 2026

The existing warehouse, stock location and material transfer implementation is retained as an approved extension. Do not expand its feature set now. Surplus material sales, PO/GRN, BOQ, payroll, subcontractor management and licensing are deferred. Keep GST/TDS and bank reconciliation hidden; do not remove existing data or introduce a parallel sales/accounting workflow.

Only fixes to existing workflows, code simplification, security, calculation accuracy, printing, deployment and verification are in scope. All work stays on development. Record actual test results; a pushed commit alone is not acceptance. Latest full backend/SQL Server and browser CI is failing as of this freeze. Resolve the CI execution blocker and run the existing tests before claiming production readiness.
