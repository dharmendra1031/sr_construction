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

Project, Site, Material and Supplier Master APIs, staff authentication and the live master frontend exist. The first Phase 5 increment adds one-time site/material opening stock posting, with immutable quantity and cost, role restrictions, and an opening-only site balance report. No adjustments, issues, purchases, RA billing or account posting APIs are complete. The frontend is connected for master CRUD; Phase 5 inventory UI remains to be connected.

Requirements should be updated **with user approval** if scope or rules change, and implementation should be feature-by-feature with contract tests.

## Phase 5 — first inventory increment

- `POST /api/opening-stock`: Admin or StoreKeeper posts one opening quantity and unit cost per `SiteId + MaterialId`. The SQL unique index also blocks concurrent duplicates. Entries are immutable; do not re-post an opening to alter stock.
- `GET /api/opening-stock`: paginated opening history with numeric site/project filters.
- `GET /api/stock/balances`: paginated, opening-only quantity/value per site and material. No stock deduction, transfer or adjustment is included yet.
- All quantities and costs are checked server-side; inactive project/site/material and missing references are blocked. Value is derived on the server, not taken from the client.
- SQLite-backed API integration tests cover initial posting, duplicate rejection, invalid references, access roles, and site scopes. SQL Server runtime validation remains pending.

Inventory integrity: once opening stock is posted, the corresponding material's unit cannot change, and its site cannot be moved to another project. Historical quantities must stay attributable to the same unit and project.

## Phase 5 — stock movements

New immutable movements use a numeric ID and record previous book quantity, signed quantity difference, who posted, and posting time. Stock Adjustment takes verified physical quantity and reason, and Site Material Issue takes issued quantity, work front and recipient. Both require opening stock, active project/site/material, and authorized staff. Site Issue rejects insufficient stock. A serializable transaction and a SQL Server update lock on the opening row serialize postings for a particular site/material. Stock balance is opening quantity + adjustments − issues; valuation uses the original opening unit cost until purchase receipt costing exists. No purchase, cash/bank or financial posting is implied. Tests use SQLite in-memory; concurrent SQL Server runtime verification remains outstanding.

## Purchase — draft increment (not posted)

Purchase Invoice Draft supports supplier, site, external supplier invoice number, invoice date, notes and up to 50 unique material lines (quantity and unit price). Database IDs are numeric identities. An invoice number must be unique within each supplier; quantities/prices and active references are validated. The server calculates every rounded line amount and draft total, and only Admin/Accountant can create. **Drafts do not increase stock, create supplier outstanding, book taxes or post payments.** Goods receipt, approval, GST/TDS and payable policies must be finalized before posting is implemented. This distinction is intentional to prevent fake inventory or financial balances.

## Phase 5 — full receipt and supplier payment increment

- `POST /api/purchase-invoices/{id}/receive` posts one full goods receipt per draft invoice. This is intentionally not a partial-delivery workflow. Only Admin and StoreKeeper may receive, with a per-invoice unique receipt constraint and transaction-scoped locks for affected site/material pairs. Once received, stock balance includes purchased quantities, even without opening stock.
- The current inventory valuation is a weighted average of opening and purchased unit costs multiplied by current quantity. It is **not** a perpetual COGS accounting ledger.
- `POST /api/purchase-payments` records cash or bank-transfer references on already received invoices. Admin or Accountant can record partial payments; overpayments, duplicate references, missing dates and fractional-paisa amounts are rejected. The allocation is immutable.
- `GET /api/supplier-outstanding` derives received invoices minus payments; draft invoices are excluded. No fictitious bank, cash, GST/TDS or general ledger postings are created by this API.
- Real SQL Server concurrency testing, browser validation, payment reversal/reconciliation, partial goods receiving, returns and tax rules remain for a later iteration.

## Phase 5 — Purchase Returns

An Admin can record an immutable partial or full supplier return against a previously received purchase invoice line, through `POST /api/purchase-returns`. The API verifies original unreturned quantity, available site stock (after issues and adjustments), and that the resulting payable is never below payments already recorded. Transaction-scoped invoice and site/material locks serialize with payment, receiving and material issue actions. Return amounts are calculated at original supplier invoice unit price and reduce both stock and supplier payable. Cash refunds, supplier credit carry-forward and tax reversals are **not** implemented; a return requiring any refund is refused until the separate refund/credit workflow exists. Returns are numeric auto-increment records, no destructive mutation of original invoice or payments.

## RA Billing — measurement draft increment

`POST/GET /api/ra-bills` stores a project-linked running-account measurement draft (bill reference, period, date, description/unit/measured quantity/rate per line). All header/line IDs are numeric SQL identities. Active projects, date ordering, quantity precision, duplicate reference per project and Admin/ProjectManager roles are checked. Line amounts and total are server-calculated. **These are not certified/issued customer invoices**; no client receivable, GST/TDS, retention, prior cumulative measurement, bank/cash, credit note or ledger entries are created. Verified BOQ quantities, certification and accounting policies must be designed before an Issue/Approve action exists.

## Customer Master and Purchase History

- Customer master supports numeric `Id`, unique uppercase code, name, optional contact/phone/city, active/inactive, search, pagination and role-based create/update (Admin, Accountant only). Read access requires authentication. The customer receivable is intentionally `null`, not an artificial zero, until issued sales invoices and customer allocations exist.
- Purchase History is a read-only **material-wise register of posted receipts** (not drafts) from existing purchase invoices/lines, with related purchase returns deducted from quantity and value. It supports supplier, project, site, material, invoice date range and free-text search filters with server-side pagination. Each row uses the existing numeric invoice line ID; no duplicate purchase ledger table or fake accounting entry is introduced.
- Customer-to-project linking and certified RA billing remain separate; no name-based implicit joins.

## RA Bill Issue — Stage 1

Admin can issue an existing RA measurement draft once using `POST /api/ra-bills/{id}/issue`, specifying an active numeric `CustomerId` and confirming verified measurements. The server calculates the gross line total and records an immutable `RaBillIssue` with its own numeric SQL identity, customer name snapshot, timestamp and actor. A unique RA Bill ID constraint and serialized transaction prevent duplicate issue. The customer is explicitly chosen; the old free-text project client name is never used as an implicit join. `GET /api/sales-history` returns issued bills only with project/customer/date/search filters. **This is a pre-tax RA bill register, not a statutory GST tax invoice, tax/retention calculation, client payment collection or balanced customer/cash/bank ledger.** These require separate reviewed business rules and workflows. Project draft values remain untouched after issue.

## Sales Credit Adjustments and Customer Statement

- Admin can record an immutable, pre-tax `SalesCreditNote` against an issued RA bill via `POST /api/sales-credit-notes`. SQL identities are numeric. Credits have a unique normalized number, date, amount, reason, author and timestamp. Multiple partial credits may be applied up to the issued amount; per-bill posting is serialized with a transaction-scoped SQL Server application lock to prevent oversubscription.
- The issued bill retains its original amount; `CreditedAmount` and `OpenAmount` are derived from the posted credits. No stock transaction, cash refund, customer payment receipt, or GST/tax credit note is created.
- `GET /api/customer-ledger?customerId=...` returns a customer-specific **read-only pre-tax billing statement** with issued RA debits and internal credit-note credits, sorted by posting time and a running balance. It is **not** a general ledger or bank-reconciled customer receivable ledger. Customer payment allocations and statutory tax treatment remain separate follow-up work.

## Cash/Bank Account Foundation (No external payment posting)

- A single `MoneyAccount` table holds Cash (1) and Bank (2) accounts with numeric SQL identity keys, unique uppercase codes, immutable opening date/balance, active status, currency INR by current product convention, bank name and **only the optional last four digits**. Full account numbers and bank credentials are never collected. Admin/Accountant can create or toggle active status. Opening balances cannot be silently rewritten.
- `MoneyTransfer` creates one immutable internal account-to-account transfer voucher with numeric identity, unique reference, date, amount, notes and actor. Both accounts must exist, be active and distinct; date cannot precede either opening date. Every posting checks available account balance and serializes with per-account SQL Server application locks acquired in numeric order. Duplicate references and transfers exceeding available balance are rejected. Account balance is derived from opening balance plus incoming minus outgoing transfers; there is no stored balance to drift.
- `GET /api/money-accounts` and `GET /api/money-transfers` expose paginated data. **These are internal registers, not reconciled bank statements, customer receipts, supplier payment allocations or a general ledger.** Earlier PurchasePayment records do not debit these accounts; customer collection, expenses, reversals, bank reconciliation and double-entry journal integration remain pending.

## Customer Receipts, Supplier Funding and Cash/Bank Day Book

- `POST /api/customer-receipts` creates an immutable customer receipt with numeric identity linked to an **issued** RA Bill and an active Cash/Bank account. It requires an explicit reference/date, positive 2-decimal amount, date not before account opening or bill date, and caps collection at issued amount less posted credit notes and previous receipts. Serializable transaction and RA Bill + account application locks protect concurrent collection and credit adjustments. A receipt increases the selected account balance and reduces the bill's `OpenAmount`, without modifying the issued amount. No actual bank payment is initiated.
- `POST /api/supplier-payment-allocations` lets Admin/Accountant assign an **existing recorded** PurchasePayment exactly once to a Cash/Bank account. Method must match Cash or BankTransfer and account must have sufficient funds; payment date cannot precede account opening. Account and payment locks plus a unique PurchasePayment FK prevent double allocation. This funding decreases the account balance but **does not reduce supplier outstanding again**, since the payment already did so when recorded. Historical payments remain unallocated until reviewed; no automatic deduction or implicit migration posting.
- Cash/Bank balances are derived from opening balance + internal transfers + allocated customer receipts - allocated supplier payments. `GET /api/supplier-ledger?supplierId=...` derives a payable statement from received purchase invoices, supplier returns and recorded payments. `GET /api/day-book` derives cash/bank receipt/outflow movements from transfers, customer receipts and funded supplier payments, with optional account/date filters. The Day Book is **not** a balanced statutory general ledger; it excludes unallocated purchase payments, taxes, bank fees, other expenses and unreconciled external activity.
- No reversal, bounce, refund, withholding, tax calculation, journal posting or bank statement matching is implemented yet. These are mandatory follow-up workflows before production accounting.

## Consolidated Outstanding Report

- `GET /api/outstanding-report` returns a read-only paginated party summary with `type=All|Customer|Supplier` and name/code search. Customer rows come before Supplier rows, ordered by numeric master IDs. The total includes all matching parties, including inactive/no-activity/settled masters; it does not claim to count only open accounts.
- Customer balance = **Issued RA amount − internal Credit Notes − Customer Receipts**. Supplier balance = **Received Purchase amount − posted Returns − recorded Supplier Payments**, whether those payments have been funded from a money account or not. Draft documents are excluded. Open document counts use positive unpaid bill balances, and last activity uses actual posting timestamps.
- This first version is **consolidated across all projects**. It does not invent a project allocation for customers/suppliers that span multiple projects. Customer amounts are pre-tax; supplier amounts use material invoice values. GST/TDS, retentions, refunds, reversals and bank reconciliation remain pending. It is not a statutory financial statement.

## Customer Receipt Reversal — audited correction

- A mistaken customer receipt can be corrected once through `POST /api/customer-receipt-reversals/receipt/{receiptId}`, **Admin only**, requiring a posting date and nonblank reason. The original receipt is never edited or deleted. A separate `CustomerReceiptReversal` record with numeric SQL ID, unique original receipt ID, posting actor and timestamp creates the audit trail; second attempts return conflict. The reversal date cannot predate the receipt date.
- Before posting, the operation acquires the existing RA Bill and Cash/Bank locks in order, recalculates the account balance, and rejects a reversal that would leave the account negative. The single serializable transaction posts the reversal atomically, even under simultaneous attempts. An inactive account may still be corrected when funds are available; no new customer payment is generated.
- RA OpenAmount, credit-note caps, further customer payment limits and consolidated Customer Outstanding count only **unreversed** receipts. Customer Ledger retains both original receipt credit and the correction debit in timestamp order. The Cash/Bank Day Book similarly displays the original inflow and the correction outflow; money balance excludes the reversed receipt. Both entries remain auditable.
- This workflow corrects erroneous internal recording only. **It does not issue a refund, instruct a bank to move money, reverse supplier payments, apply GST/TDS, or perform bank reconciliation.** Actual money returned to customers needs a distinct approved refund workflow.
