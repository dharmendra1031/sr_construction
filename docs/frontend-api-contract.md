# SR Construction — frontend/API traceability

**Source of truth:** `assets/data.js` and `assets/app.js` on `main`.  
**Business:** building construction, not a retail POS.  
**Architecture:** One repository, one ASP.NET Core 10 API, one SQL Server database, existing Bootstrap UI.  
**Status:** Contracts are a design baseline; planned endpoints are **not yet implemented**.

## Screen inventory (24 routes)

| Screen ID | UI title | Display fields (exact frontend keys) | Proposed API | State |
| --- | --- | --- | --- | --- |
| `#overview` | Overview | summary metrics | `GET /api/dashboard` | Planned |
| `#projects` | Projects | `code`, `name`, `client`, `location`, `manager`, `progress`, `budget`, `status` | `GET/POST /api/projects; GET/PUT /api/projects/{id}; PATCH /api/projects/{id}/status` | Backend available |
| `#sites` | Construction Sites | `code`, `site`, `project`, `location`, `supervisor`, `stage`, `status` | `GET/POST /api/sites; GET/PUT /api/sites/{id}; PATCH /api/sites/{id}/status` | Backend available |
| `#items` | Material / Item Master | `code`, `name`, `category`, `unit`, `rate`, `min`, `status` | `GET/POST /api/materials; GET/PUT /api/materials/{id}; PATCH /api/materials/{id}/status` | Backend available |
| `#opening` | Opening Stock | `number`, `date`, `project`, `material`, `qty`, `unit`, `rate`, `value`, `status` | `GET/POST /api/opening-stock` | Backend + live UI |
| `#adjustment` | Stock Adjustment | `number`, `date`, `project`, `material`, `system`, `physical`, `difference`, `reason`, `status` | `/api/stock-adjustments` | Planned |
| `#valuation` | Stock Valuation | `code`, `name`, `project`, `qty`, `unit`, `rate`, `value` | `GET /api/stock/balances` | Opening-only read UI |
| `#suppliers` | Supplier Management | `code`, `name`, `contact`, `phone`, `city`, `balance`, `status` | `/api/suppliers` | Backend available |
| `#purchase` | Purchase Invoices | `number`, `date`, `supplier`, `project`, `material`, `amount`, `balance`, `status` | `/api/purchase-invoices` | Planned |
| `#purchaseReturns` | Purchase Returns | `number`, `date`, `supplier`, `project`, `reference`, `material`, `qty`, `amount`, `status` | `/api/purchase-returns` | Planned |
| `#purchasePayments` | Purchase Payments | `number`, `date`, `supplier`, `reference`, `account`, `mode`, `amount`, `status` | `/api/supplier-payments` | Planned |
| `#supplierOutstanding` | Supplier Outstanding | `code`, `name`, `invoiceCount`, `lastInvoice`, `balance`, `oldestDue`, `status` | `GET /api/reports/supplier-outstanding` | Planned |
| `#purchaseHistory` | Purchase History | `number`, `date`, `supplier`, `material`, `project`, `qty`, `amount`, `status` | `GET /api/purchase-invoices` | Planned |
| `#customers` | Customer Management | `code`, `name`, `contact`, `phone`, `city`, `balance`, `status` | `/api/customers` | Planned |
| `#sales` | Sales Invoices / RA Bills | `number`, `date`, `customer`, `project`, `description`, `amount`, `balance`, `status` | `/api/ra-bills` | Planned |
| `#salesReturns` | Sales Returns / Credit Notes | `number`, `date`, `customer`, `project`, `reference`, `reason`, `amount`, `status` | `/api/credit-notes` | Planned |
| `#salesHistory` | Sales History | `number`, `date`, `customer`, `project`, `description`, `amount`, `received`, `status` | `GET /api/ra-bills` | Planned |
| `#cash` | Cash Account | `number`, `date`, `account`, `description`, `project`, `receipt`, `payment`, `balance` | `/api/cash-transactions` | Planned |
| `#bank` | Bank Account | `number`, `date`, `account`, `description`, `project`, `receipt`, `payment`, `balance` | `/api/bank-transactions` | Planned |
| `#customerLedger` | Customer Ledger | `date`, `number`, `customer`, `project`, `description`, `debit`, `credit`, `balance` | `GET /api/reports/customer-ledger` | Planned |
| `#supplierLedger` | Supplier Ledger | `date`, `number`, `supplier`, `project`, `description`, `debit`, `credit`, `balance` | `GET /api/reports/supplier-ledger` | Planned |
| `#dayBook` | Day Book | `date`, `number`, `type`, `party`, `project`, `description`, `debit`, `credit` | `GET /api/reports/day-book` | Planned |
| `#outstanding` | Outstanding Report | `party`, `type`, `project`, `invoices`, `lastDate`, `amount`, `status` | `GET /api/reports/outstanding` | Planned |
| `#siteIssues` | Site Material Issues | `number`, `date`, `project`, `workFront`, `material`, `qty`, `unit`, `issuedTo`, `status` | `/api/material-issues` | Planned |

## First four API ⇄ frontend adapters

These mappings **do not change the approved UI markup**. Use a thin mapper in the frontend API layer. Do not rename canonical backend entities to presentation-specific keys.

| Frontend screen | Read JSON from API | Map for table | Write request |
| --- | --- | --- | --- |
| Projects | `GET /api/projects` | `client=clientName`, `manager=managerName`, `budget=contractValue`, `progress=progressPercentage`, `status=isActive ? "Active" : "Inactive"` | `{code,name,clientName,location,managerName,contractValue,progressPercentage}` |
| Sites | `GET /api/sites` | `site=name`, `project=projectName`, `supervisor=supervisorName`, `stage=workStage`, `status=isActive ? "Active" : "Inactive"` | `{projectId:int,code,name,location,supervisorName,workStage}` |
| Material Master | `GET /api/materials` | `rate=standardRate`, `min=reorderLevel`, `status=isActive ? "Active" : "Inactive"` | `{code,name,category,unit,standardRate,reorderLevel}` |
| Supplier Management | `GET /api/suppliers` | `contact=contactName`, `balance=outstandingBalance` (nullable until the supplier ledger is implemented), `status=isActive ? "Active" : "Inactive"` | `{code,name,contactName,phone,city}` |

All API list endpoints currently return `{items,total,page,pageSize}`, not an array. IDs must remain **numeric**. Do not use project names or material names as foreign keys. The topbar project list must come from `GET /api/projects` and use numeric project IDs. Material stock quantity belongs to **site-wise inventory**, not the item master.

## Current frontend gaps found by review

1. `assets/data.js` still supplies illustrative local records; current forms only perform HTML validation and do **not** persist.
2. `assets/app.js` currently generates generic input controls from table columns; purchase invoices, returns, RA bills, stock documents and account vouchers need **feature-specific header + line** forms. Do not post financial records through the generic form.
3. The frontend project selector uses hardcoded project names; it must resolve server numeric IDs. Supplier/customer/material selectors must resolve their own master IDs.
4. Current backend is protected by bearer authentication, but the frontend has no login/session flow yet.
5. Dashboard and account totals are static examples. They must be read from posted documents/ledger queries, not from summed arbitrary preview rows.
6. Most 24 screens have no live API. The four master modules are backend-only pending frontend integration.

## Non-negotiable integrity requirements

- Every site stock transaction references `SiteId` and `MaterialId`, both integer foreign keys. Project is derived from Site.
- Make stock posting and ledger posting atomic; duplicate posting and negative stock are forbidden unless approved exception policy exists.
- A saved purchase invoice is not necessarily a physical receipt: record delivery/GRN separately if business process requires it.
- Compute `amount`, `balance`, `value`, `systemQty`, and `difference` on the server; do not trust those values from forms.
- Distinguish customer **credit notes** from a physical materials sale return. Construction RA billing requires scope confirmation.
- Enforce roles server-side, and handle 400/401/403/409/429 gracefully in the frontend.
- Keep zero hardcoded company transaction records in the production database and don't silently replace a failed API response with fake data.
- Maintain integration tests for duplicate codes, invalid references, concurrent posting, totals, permissions and pagination.

## Screen-by-screen business notes

- **Projects (`#projects`):** client→clientName, manager→managerName, progress→progressPercentage, budget→contractValue, status←isActive.
- **Construction Sites (`#sites`):** site→name, project→projectName (display), projectId required for writes, supervisor→supervisorName, stage→workStage, status←isActive.
- **Material / Item Master (`#items`):** rate→standardRate, min→reorderLevel, status←isActive; material has no stock balance.
- **Opening Stock (`#opening`):** date, siteId, lines[materialId, quantity, unitCost]; number generated server-side; one-time posting.
- **Stock Adjustment (`#adjustment`):** physical count, reason, siteId, materialId; system quantity computed server-side; reviewed posting.
- **Stock Valuation (`#valuation`):** qty and value calculated from posted stock transactions and valuation method.
- **Supplier Management (`#suppliers`):** balance is derived read-only, never editable by a generic form.
- **Purchase Invoices (`#purchase`):** invoice header + lines/materialId/siteId; gross/balance computed; prevent duplicate supplier invoice.
- **Purchase Returns (`#purchaseReturns`):** original purchase item line link, qty <= returnable; stock and payable reverse in transaction.
- **Purchase Payments (`#purchasePayments`):** supplierId, allocations, bankAccountId, amount; payable changes transactionally.
- **Supplier Outstanding (`#supplierOutstanding`):** read-only derived from posted invoices/payments/returns.
- **Purchase History (`#purchaseHistory`):** same purchase documents with filters/date range, not duplicated table.
- **Customer Management (`#customers`):** client balance is derived, not writable.
- **Sales Invoices / RA Bills (`#sales`):** construction work measurement/RA bill, not retail POS sales; bill items/retention policy TBD.
- **Sales Returns / Credit Notes (`#salesReturns`):** credit note against certified RA bill, not stock return.
- **Sales History (`#salesHistory`):** same RA bills filtered by dates/status.
- **Cash Account (`#cash`):** accountId, debit/credit ledger postings and site metadata.
- **Bank Account (`#bank`):** bank account reference, debit/credit, external payment reference.
- **Customer Ledger (`#customerLedger`):** read-only derived client ledger transactions.
- **Supplier Ledger (`#supplierLedger`):** read-only derived vendor ledger transactions.
- **Day Book (`#dayBook`):** read-only chronological posted journal entries.
- **Outstanding Report (`#outstanding`):** read-only client receivable/vendor payable report.
- **Site Material Issues (`#siteIssues`):** siteId, workFront, line materialId/qty; issued stock must be available.

## Implementation order

**Auth → 3 master screen integration → Suppliers → site opening stock → receiving/adjustments/issues → purchase returns/payments → RA billing/credit notes → cash/bank/ledgers/reports.** Keep each feature vertical (UI read/write, API, schema, tests). Never mark a screen complete merely because a sample table renders.

## Phase 4 integration note

The four master screens use live authenticated APIs, and the project filter sends numeric `projectId`
to the site list endpoint. Forms use the contract mappers, not table-field payloads.
Other screens deliberately show a not-yet-available message rather than demo financial data.
The overview no longer displays preview aggregates. Login is held in memory; a reload requires
re-authentication. UI CRUD and live SQL Server end-to-end verification remain to be performed
before any production release.

### Phase 5 opening / valuation mapping

Opening Stock and Stock Valuation screens read paginated authenticated API results. Both use numeric project filters. Opening posts an immutable `{siteId,materialId,quantity,unitCost}` payload, with server-calculated value and a unique site/material opening. Stock Valuation shows opening balances updated by posted physical adjustments and site issues at opening unit cost. This is not yet a purchase-based weighted-average valuation. General master edit/status actions are not available for opening entries.

### Stock adjustments and issues

`#adjustment` uses `GET/POST /api/stock-adjustments` with numeric `siteId`, `materialId`, verified `physicalQuantity`, and `reason`. `#siteIssues` uses `GET/POST /api/site-material-issues` with numeric IDs, `quantity`, `workFront` and `issuedTo`. Both pages show posted immutable records. The drawer checks the current `GET /api/stock/balances?siteId=...&materialId=...` before enabling submission, while the API remains authoritative and rejects insufficient quantities. Stock valuation shows opening unit cost until purchasing/weighted average cost is implemented.

### Purchase invoice draft UI

`#purchase` lists authenticated `GET /api/purchase-invoices` data. Admin and Accountant can create via `POST /api/purchase-invoices` with numeric supplier/site/material IDs and an array of invoice lines. Each material may occur once. The UI shows Draft status, server-calculated amount and a blank balance (not a payable). It does **not** trigger inventory receipt, supplier outstanding, cash/bank posting, or payment allocations.

### Received purchase invoices, payment history and outstanding

The purchase detail modal offers **Receive all materials** only to Admin/StoreKeeper on draft invoices, after confirmation. Received invoices show actual supplier outstanding. Admin/Accountant may record payments against that outstanding with a payment date, mode and unique reference. The `#purchasePayments` and `#supplierOutstanding` views use the live API and show no invented bank account or due date. The payment record is a payable allocation, not evidence that an external bank transfer was reconciled.

### Purchase returns

The `#purchaseReturns` screen lists actual `GET /api/purchase-returns` records. Admin can open a received Purchase Invoice, choose a still-returnable material line, quantity and reason, then `POST /api/purchase-returns`. The invoice details show returned and returnable quantities and returned amount. Site stock and supplier outstanding are recalculated from posted records. No refund or supplier credit note is silently posted.

### RA measurement drafts

The `#sales` (RA Bills) screen now reads `GET /api/ra-bills`, and Admin/ProjectManager can create multi-line measurement drafts through the existing Bootstrap drawer using `POST /api/ra-bills`. Project and period fields are required and totals are server calculated. Detail shows work lines; balance remains blank because no customer invoice or receivable has been certified.

### Customer Master and Purchase History

The `#customers` page uses `GET/POST/PUT/PATCH /api/customers` via the existing master drawer. Only Admin/Accountant can edit; all authenticated roles can view. Customer balance is shown as unavailable pending certified sales posting.

The `#purchaseHistory` page reads `GET /api/purchase-history`, with search, invoice date range and project filtering. It shows received invoice material lines, gross/returned/net quantities and value; drafts do not appear. Returns adjust the historical net rather than overwriting the original invoice.

### Issue RA bill and sales history

In `#sales`, only Admin can use **Issue RA bill** on a positive-value Draft. The drawer loads active Customer masters, requires explicit customer selection and verified-measurement confirmation, and sends `POST /api/ra-bills/{id}/issue`. Issued bills show their saved customer identity and status. The `#salesHistory` page lists only issued records from `GET /api/sales-history` and allows search, date range and project filtering. Amount is a pre-tax measured-work value, with no invented customer payment or ledger balance.

### Sales Credit and Customer Billing Statement

Admin can open an Issued RA Bill and use **Credit adjustment** to post a pre-tax partial/full credit note against its remaining open amount. The `#salesReturns` view lists posted credits from `GET /api/sales-credit-notes`. Customer Management details offer **Billing statement**, opening `#customerLedger` with the selected numeric Customer ID; the page reads `GET /api/customer-ledger?customerId=...` and shows issued RA debits and credit adjustments. This does not represent cash receipts, GST credit notes, stock returns or a balanced general ledger.

### Cash and Bank Account Foundation

The existing `#cash` and `#bank` screens now show real accounts from `/api/money-accounts?type=Cash|Bank` rather than placeholder cash/bank vouchers. Admin/Accountant can create opening accounts using the existing Bootstrap drawer, change active status and make internal transfers to another active account from account details. Transfer amount is validated by the server under account locks. The `#moneyTransfers` screen lists immutable internal transfer vouchers. No external bank action or payment reconciliation is performed.

### Customer Collections, Supplier Funding and Day Book

- `#sales`: Admin/Accountant can open an issued RA Bill with positive outstanding and choose **Record receipt**. Active Cash/Bank accounts are loaded, with mandatory receipt reference, date and amount. API validates all limits and posts the receipt atomically; the billed amount remains immutable and open amount is reduced.
- `#purchasePayments`: recorded payments show **Unallocated** or **Funded** based on a persisted funding allocation. Admin/Accountant can open Unallocated entries, choose an active matching account with sufficient balance and post an immutable allocation. The original supplier payable is **not** subtracted twice.
- Supplier details open `#supplierLedger` for the selected numeric supplier ID; customer details still open `#customerLedger`. `#dayBook` reads real posted Cash/Bank movements and provides date filters. These are read-only derived registers, not GST registers or real bank statements.

### Outstanding Report

The `#outstanding` screen queries `/api/outstanding-report` using server pagination, party name/code search and All/Customers/Suppliers filter. It shows issued/received value, credits/returns, recorded payments, count of open documents, latest posting date and current balance; fully settled and no-activity parties remain visible. A row's **View party statement** opens Customer or Supplier Ledger by numeric master ID. The report is consolidated across all projects and is not a GST/bank-reconciled report.

### Correct mistaken customer receipt

The `#customerReceipts` page lists recorded customer payments and their reversible status. Open a **Recorded** receipt as Admin, choose **Reverse receipt**, provide reversal date and reason and confirm the correction. `POST /api/customer-receipt-reversals/receipt/{id}` records the audit entry. Reversed receipts remain visible with their original amount and correction reason/date; the reversal action is hidden for them. Cash/Bank and customer outstanding figures update from the posted correction. The action **does not initiate an external refund or bank transfer**.
