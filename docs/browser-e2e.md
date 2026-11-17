# SR Construction — Browser E2E

The separate `Browser E2E` GitHub workflow runs a **real Chromium browser**, the **Release-published** ASP.NET Core API, SQL Server 2022 and the static Bootstrap frontend served from the same published origin. It is not a mock API test.

Coverage:
- Invalid credentials are rejected and the workspace stays hidden
- Admin login opens the authenticated project list
- Project and Site are created through the actual Bootstrap forms; SQL records are retrieved through the API
- Logging out hides the workspace; logging back in reloads persisted records
- Mobile navigation can open the Site register with the posted record

The workflow creates an isolated test database and a one-time CI administrator. It does not use production data. It runs separately from Backend CI. A screenshot and backend logs are uploaded on failure.

To run manually, provide a disposable SQL Server connection in `ConnectionStrings__DefaultConnection`, set `Auth__SigningKey` and `SR_ADMIN_*` values, apply EF migrations, initialize the administrator, publish the API and launch the published DLL on port 5055. The published application serves `/` and `/assets/*` as well as `/api/*`. Then:

```sh
npm install --no-save --no-package-lock playwright@1.65.1
npx playwright install chromium
SR_BROWSER_URL=http://localhost:5055 node tests/browser/smoke.cjs
SR_BROWSER_URL=http://localhost:5055 node tests/browser/finance.cjs
```

This is a **smoke suite**, not proof of production readiness. Additional billing/posting UI paths, browser engines, device testing, TLS/IIS hosting, tax, banking and reconciliation still need coverage.

The workflow first applies EF migrations and initializes its CI administrator, then **publishes the API and frontend together in Release mode** and launches `SRConstruction.Api.dll` from the output directory. The publish check requires `wwwroot/index.html` and bundled frontend assets, and the smoke suite confirms the assets load through the API host. No separate Python frontend server is used. The test environment sets `ConnectionStrings__DefaultConnection` explicitly, overriding the default LocalDB setting. Real browser writes/reads exercise that configured SQL Server database; this detects broken publish output or database configuration wiring without exposing database details in a public health endpoint.

## Financial posting browser E2E

`tests/browser/finance.cjs` runs after the master-data smoke suite against the same isolated SQL Server CI database and the **Release-published API**. Every posting action is performed through the live Bootstrap UI, using a fresh uniquely named set of numeric project/site/material/supplier/customer/account records:

1. Create supplier purchase draft (10 bags × ₹100) and receive it into stock; verify stock 10 and supplier payable ₹1,000.
2. Record ₹200 supplier payment; verify outstanding ₹800 while Bank still has ₹500 until the payment is explicitly funded.
3. Allocate the recorded payment to Bank; verify Bank ₹300 and supplier payable remains ₹800 (no double deduction).
4. Create ₹1,500 RA measurement draft, issue it to a selected Customer, and record ₹400 into Bank.
5. Verify RA balance ₹1,100, Bank ₹700, consolidated Customer/Supplier Outstanding ₹1,100/₹800, Customer/Supplier Ledger ₹1,100/₹800, and Day Book ₹400 inflow / ₹200 outflow.

Every step must post through the browser and checks its real HTTP response; final balances are read directly from the authenticated API in the test browser context. This does **not** initiate bank transfers, apply GST/TDS, certify statutory invoices or cover every error/reversal scenario.

## Financial safeguards and receipt reversal E2E

The real-browser financial suite also validates rejected duplicate supplier payments, overpayments, duplicate funding allocations, and customer overcollection (HTTP 409). Anonymous (401) and Accountant (403) reversal requests are denied; test user identity uses numeric auto-increment ID in the isolated CI SQL database.

The Bootstrap receipt correction form is tested first with insufficient bank balance, producing a visible error without changing the original receipt. After the money is restored, reversal succeeds once. The tests verify reversal audit, unchanged original receipt, duplicate reversal rejection, RA receivable, Customer Ledger, Customer Outstanding, Cash/Bank balance and Day Book. Internal transfers in this test are bookkeeping entries, not real bank instructions.

## Bank Reconciliation

Select **Accounts → Bank Reconciliation**, choose an active bank account, record each bank statement transaction with its bank reference, and match it against an existing booked transaction with the same account, direction and amount. The Admin can enter the bank's dated closing balance. A summary compares bank closing and derived book balance as of that date, and shows unmatched book and statement entries. Matching never creates money movements. This batch supports manual entry and irreversible one-to-one matching only; CSV import, correction/unmatch audit and live bank-provider integrations remain future work.

## Bank statement CSV import and correction

The Accounts → Bank Reconciliation screen accepts a standard UTF-8 CSV file with this exact header:

`Date,Reference,Direction,Amount,Description`

Example:

```csv
Date,Reference,Direction,Amount,Description
2026-11-17,UTR-12345,In,500.00,"Customer, project payment"
2026-11-17,UTR-12346,Out,125.00,Supplier payment
```

Use ISO dates (YYYY-MM-DD), In or Out, positive rupee amounts with up to two decimal places and unique bank transaction references. Maximum 200 rows/100 KB per file. The entire import is rejected if any row is invalid or its reference duplicates a prior line; successful imports are bank-statement records only and never modify book balances.

If a statement line is matched to the wrong book entry, an Admin can choose **Correct match**, enter a reason, and confirm. An immutable audit row records the previous source and staff user ID before the active match is cleared. The line can then be matched again. **History** shows both matching and correction events; no cash/bank movement is posted. Bank statement closing snapshots are unchanged by this correction, but reconciliation status and unmatched counts update.

## GST/TDS tax posting foundation

**Accounts → GST / TDS Register → Review tax posting** is an Admin/Accountant tax preview workflow. Select a received purchase invoice or issued RA bill, check every source line, enter each HSN/SAC code and applicable GST rate, verify seller GSTIN/state and place-of-supply state, choose IntraState (CGST + SGST), InterState (IGST) or Exempt, and enter a TDS rate and applicable 2026 provision only when legally verified. Use **Preview calculation** first; only Admin can **Post approved tax**. All IDs are numeric auto-increment.

Each line has an immutable server-calculated taxable base copied from the actual saved invoice; the server rejects missing, duplicate or foreign source lines, inconsistent tax mode/state, invalid GSTIN format, unverified rates and duplicate tax postings. GST is rounded per component and line to paise (MidpointRounding.AwayFromZero). Estimated TDS uses the original taxable base (excluding separately identified GST) but is **not an actual withholding**. The dashboard register includes date/type filters and aggregate taxable/CGST/SGST/IGST/GST/gross/estimated TDS totals.

**Important:** this is a separate original-invoice tax snapshot. Existing purchase supplier payable, RA receivable, payment/receipt posting, credit notes, returns, tax adjustments, statutory filings, e-invoice/IRN, GSTR returns and TDS challans are NOT tax-adjusted. It does not issue a legally complete GST invoice or submit taxes; tax invoices need additional mandatory particulars and transaction-specific classification. Tax rates, place-of-supply rules, TDS provisions and effective dates must be verified by a qualified tax professional. The Income-tax Act, 2025 Section 393 reporting references apply for the 2026+ tax period; do not copy old 194C directly into 2026 TDS returns. No retroactive automatic changes to existing accounting ledgers.

Sources: Income Tax Department 2026 TDS Compliance https://www.incometax.gov.in/iec/foportal/help/all-topics/e-filing-services/tds-compliance ; CBIC GST invoice rules https://cbic-gst.gov.in/gst-invoice-rules.html ; CBIC GST service rates https://cbic-gst.gov.in/hindi/gst-goods-services-rates.html

Register summaries separate `PurchaseGst` (candidate input GST, **not verified ITC**) and `OutputGst` on RA bills. The combined `GstTotal` is a gross display value, **not** net GST payable. The TDS estimate assumes applicable deductions are based on the taxable value excluding separately identified GST; actual deduction timing, thresholds and GST-on-advance treatment must be independently verified. See Income Tax Department guidance on TDS and GST: https://www.incometaxindia.gov.in/documents/d/guest/circular_13_2021-pdf .

Users can also open a received Purchase Invoice or issued RA Bill detail and choose **Review GST/TDS** to preselect that invoice in the tax worksheet; this still requires deliberate classification verification and an Admin posting action.
