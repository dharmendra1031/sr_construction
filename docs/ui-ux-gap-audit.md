# SR Construction — Enterprise UI/UX Gap Audit

**Date:** 18 November 2026  
**Reviewed code:** `development` (commit `84fcb6d`)  
**Scope:** The approved 20 features in [final-scope.md](final-scope.md), including already-existing supporting screens only. **No new feature or module is approved.**

## Evidence and limitations

This is a **static source/interaction review** of `index.html`, `assets/app.css`, `assets/data.js`, `assets/app.js`, `assets/api-contract.js`, `assets/api-client.js`, `assets/bank-reconciliation.js`, `assets/invoice-tax.js`, and `assets/tax-actions.js`. Existing tests cover successful workflows, **but this audit did not capture fresh live screenshots, test with assistive technology or measure mobile touch behavior**. Visual and accessibility outcomes must be verified in a live browser before an enterprise-level UX sign-off.

**Priority:** P0 = materially misleading, blocks core work, or critical navigation; P1 = material usability/validation gap; P2 = clarity and polish. Each suggestion changes only the UI/UX of an existing feature.

## App-wide findings

| Priority | Finding | Minimal correction |
| --- | --- | --- |
| **P0** | Generic `money` formatter in `assets/app.js` sets `maximumFractionDigits:0`. Invoice, payment, receipt and ledger rows/details can **visually hide paise** although the backend stores them. | Format financial values with 2 decimals in all monetary contexts, including detail modals and export/display consistency checks; retain actual numeric amounts. |
| **P0** | Several explanatory texts describe already-built money posting, collections, reconciliation or GST/TDS actions as "pending". `Overview`, Purchase details, Sales History, Cash/Bank metadata and the topbar Help are examples. | Audit and correct copy against real workflows; differentiate original pre-tax amounts, posted withholding, cash funding and tax register from statutory filing. |
| **P1** | Generic `.data-table th` has `cursor:pointer`/hover style, but generic table headers have no sorting action. | Remove misleading sort affordance unless a given existing table genuinely supports sort. |
| **P1** | Every generic empty table uses only "No database records found"; filters do not explain why no rows match, nor help users access the source screen. | Distinguish no-data, no-filter-match, and permission/read errors; provide links only to already-implemented source workflows. |
| **P1** | `assets/app.js` uses a single generic detail modal and record drawer for workflows as different as masters, site issues, purchase invoices, customer receipts and credit notes. Important figures/actions can be buried in flat details. | Reorder existing fields into compact identity, amount, status, actions and transaction-history sections. Don't add another UI library or independent feature. |
| **P1** | Mobile navigation is a custom sidebar/scrim; no apparent focus trap, Escape handling or focus return to menu trigger. Tables require `min-width:760px` and sideways scrolling on small devices. | Verify keyboard mobile menu behavior; use safe accessible focus management and preserve table header context while scrolling. |
| **P1** | Dynamic form errors often surface via transient toast; many fields use HTML constraints without inline server validation guidance. | Keep values intact and show actionable, field-adjacent server errors; expose irreversible posting impact before final submission. |
| **P1** | `aria-live=polite` is applied to the entire `<main>`; page rerenders can announce large amounts of content. | Announce just a compact load/result/status region and move focus to changed page headings when appropriate. |
| **P2** | Sidebar exposes 28 destination screens with all groups expanded, making the key 20-feature scope visually harder to navigate. | Group, label and emphasize core workflows using existing navigation; do not delete support screens needed for current flows. |
| **P2** | `--muted:#000` globally removes the intended text hierarchy; later CSS overrides repeat many selectors. | Restore accessible secondary-text hierarchy with a minimal CSS cleanup and no theme rewrite. |

## Login and Workspace (3 screens plus login)

| Screen | Priority | Code-grounded gap | Targeted correction |
| --- | --- | --- | --- |
| **Login** | P1 | Auth token is held in the JS client variable; a reload can force a fresh sign-in and lose open form context. No session-expired explanation beyond sign-out behavior. | Make expiry/re-login messaging clear and avoid misleading silent data loss; retain safe security policy. |
| **Overview** | P1 | `overview()` renders a long flat list of navigation buttons, mixed with stale availability text; no clear main action. | Present a short, logically grouped set of entry points to existing 20 workflows; remove outdated text. |
| **Projects** | P2 | Flat project row/detail gives contract value and progress equal visual weight to codes and other fields; generic edit feedback. | Clarify project identity, active status, contract value and progress hierarchy; label validation around edit fields. |
| **Construction Sites** | P2 | Project/site hierarchy is mainly shown as table text or a filter rather than a clear context in the record detail. | Keep parent project and site identity visible in the same view and when using project filter. |

## Inventory (5 screens)

| Screen | Priority | Code-grounded gap | Targeted correction |
| --- | --- | --- | --- |
| **Product / Item Master** | P1 | Unit/rate fields are free-entry; changes to already-stocked units can fail only after submission. | Explain existing unit-change restrictions inline; retain entered values after error. |
| **Opening Stock** | P1 | One-time irreversible posting is explained in a paragraph, but form has no quantitative before-post summary. | Show site, material, entered qty, unit cost, amount and duplicate rule before confirmation. |
| **Stock Adjustment** | P1 | Current availability is loaded, but physical count-to-variance is not previewed beside the form before posting. | Show book qty, new physical qty, calculated difference and sign (increase/decrease) before approval. |
| **Stock Valuation** | P1 | Table mixes available qty, average cost and total but does not make the valuation basis / as-of context conspicuous. | Clearly label estimated weighted-average acquisition value; align numbers and distinguish totals from per-unit rates. |
| **Site Material Issues** | P1 | Available stock displays, but resulting remaining qty and material issue consequences are not previewed. | Show before/issue/after qty and recipient/work-front confirmation using existing values. |

## Purchase (6 screens)

| Screen | Priority | Code-grounded gap | Targeted correction |
| --- | --- | --- | --- |
| **Supplier Management** | P2 | Contact, state and outstanding share generic detail form; no clear link between supplier identity and financial context. | Put contacts and account balance in separate labeled groups and link to existing supplier ledger. |
| **Purchase Invoice** | **P0** | Up to 50 lines can be entered in a narrow 490px drawer without live line-total / invoice-total preview; status transitions are hidden inside a generic detail modal. | Add compact calculated subtotal and clearly distinguish Draft vs Received, stock effect and payable effect before Receive. |
| **Purchase Return** | **P0** | The Purchase Returns screen has `action:null`; new return is launched only from an eligible Purchase Invoice detail. | Show a contextual "Return material" entry to the existing purchase-invoice/return workflow, including selected invoice and returnable qty. No duplicate return API. |
| **Purchase Payment** | P1 | `Unallocated` vs `Funded` statuses are present but supplier payable effect and cash/bank funding moment are difficult to distinguish. | Separate "Recorded payment" and "Funded from account" in visible copy, amount breakdown and confirmation. |
| **Supplier Outstanding** | P1 | One balance per supplier; no direct scoped list of underlying received invoices from this screen. | Link each row to the existing invoice/ledger breakdown and label cash payments vs withheld TDS distinctly. |
| **Purchase History** | P2 | Register shows returns netted but cannot quickly explain which posted returns produced the net value. | Cross-link purchase history rows with existing received invoice / return details. |

## Sales (5 screens)

| Screen | Priority | Code-grounded gap | Targeted correction |
| --- | --- | --- | --- |
| **Customer Management** | P2 | Customer identity and receivable are in one generic master layout. | Surface customer status, identity and existing billing statement as separate clear sections. |
| **Sales Invoice / RA Bill** | **P0** | Sidebar says "Sales Invoices / RA Bills", but page title is "RA Bills"; issued bill, receipt and credit values are spread across a table, generic detail and different screens. | Use one consistent **Sales Invoice / RA Bill** name, keep the existing issue workflow, and summarize original invoice, credited, collected and still due in the bill detail without changing backend amounts. |
| **Sales Return / Credit Notes** | **P0** | `salesReturns` has `action:null`, so users cannot start a credit note from that screen. They must find an issued bill in Sales Invoices and choose "Credit adjustment". | Add a direct entry point from the existing Sales Return screen to select an eligible issued RA bill, reusing the current credit-note form and API; preserve unpaid cap and admin approval. |
| **Sales History** | P1 | Issued bills shown without a clear link to their receipts and credit notes; page copy still says payments/tax pending. | Show issued amount, credited, collected and outstanding context with links to the existing records; correct stale text. |
| **Customer Receipts** | P1 | `action:null` on the receipt register means payment entry begins from Sales Invoice detail, not the current screen. | Offer a contextual way to choose the existing issued bill before opening the existing receipt form; clarify posted vs reversed state and affected bank account. |

## Accounts (9 screens)

| Screen | Priority | Code-grounded gap | Targeted correction |
| --- | --- | --- | --- |
| **Cash Account** | P1 | Opening, current balance, transfers and actual customer/supplier postings are not broken down in the account detail. | Keep account status, opening, available book balance and existing transactions distinctly labeled; avoid implying external payments are executed by the app. |
| **Bank Account** | P1 | Bank detail has account balance and transfers, while matching activity is in another screen; subtitle suggests no reconciliation. | Add a context link to existing Bank Reconciliation and correct account/reconciliation copy. |
| **Bank Reconciliation** | P1 | Manual entry, CSV import, matching, correction and closing snapshots share one lengthy interface. | Clarify sequence: choose bank → unmatched items → match/correct → closing, with obvious status and confirmation. |
| **GST / TDS Register** | P1 | Date-filtered invoice totals and **all-time** adjustment/withholding totals appear together; important but potentially misleading. Verification, credit note and TDS forms are dense. | Visually separate all-time vs filtered figures, highlight provisional/verified distinctions and keep posting confirmations near amounts. No statutory claim. |
| **Internal Transfers** | P1 | Register has `action:null`; transfer starts from a Cash/Bank account detail. | Add an entry point to the existing transfer workflow and show From/To balances and account impact before posting. |
| **Customer Ledger** | P1 | Ledger requires navigation via Customer Management/Outstanding; no customer chooser on its own screen. | Allow selecting an existing customer in-page, show opening/closing contextual totals and preserve balance direction. |
| **Supplier Ledger** | P1 | Same navigation dependency as Customer Ledger; withholding is a separate ledger entry but easily confused with payment. | In-page supplier selection and clearly distinguish invoice, return, supplier payment/reversal and TDS withheld. |
| **Day Book** | P1 | Date filters are present; no direct bank/cash account filter is exposed even though API supports an account ID. | Reuse existing account filter, and clearly separate Money In vs Money Out / book entries vs bank statement records. |
| **Outstanding Report** | P1 | Customer and supplier values share the same table despite different tax/withholding meaning; many columns, horizontal scrolling. | Retain Customer/Supplier switcher and label credits, payments, TDS and pre-tax basis clearly, with direct statement navigation. |

## Fix order — without adding a feature

1. **P0:** Preserve 2-decimal financial display and remove misleading messages.
2. **P0:** Make existing Purchase Return and Sales Return workflows accessible from their own screens.
3. **P0:** Make existing Purchase Invoice and Sales Invoice detail/entry views financially legible (draft, posted, paid, credited and remaining).
4. **P1:** Improve read-only report filters and drilldowns using current endpoints only.
5. **P1:** Standardize inline error, loading, empty and confirmation states, with keyboard/mobile checks.
6. **P2:** Clean the compact typography/navigation hierarchy and CSS duplication.

**Acceptance:** Actual desktop/mobile Chromium workflow inspection with screenshots, keyboard navigation, readable rupee-paisa precision, role-specific allowed actions, full API/browser/SQL regression, unchanged original posted amounts. **No change to the approved 20-feature scope.**


---

## Implementation status — 19 November 2026

This is an **update**, not a change to the historical 18 November static audit above.
The entries above describe the code at commit `84fcb6d`; do not interpret them
as still-open defects on `development`.

**Verified code:** `0496cb7`. Backend CI (incl. SQL Server integration) and Chromium
Browser E2E succeeded on this commit:

- Backend CI: https://github.com/dharmendra1031/sr_construction/actions/runs/44509661700
- Browser E2E: https://github.com/dharmendra1031/sr_construction/actions/runs/44509661670

| Original gap | Current outcome |
| --- | --- |
| Monetary display hides paise | **Fixed:** 2-decimal INR across standard money views |
| Misleading sort header | **Fixed:** non-sortable table headers no longer promise sorting |
| Navigation and initial overview flatness | **Improved:** grouped workspace shortcuts, correct statement links |
| Mobile Escape/focus and horizontal tables | **Improved:** menu Escape/focus return and keyboard-focusable sideways-scroll table regions; screen-reader/device audit still needed |
| Entire main `aria-live` | **Fixed:** dedicated compact status announcements |
| Secondary typography black | **Fixed:** muted-text hierarchy restored |
| Error handling and form loss | **Improved:** field-adjacent API validation messages, unsaved-draft discard confirmation, and session-expiry explanation |
| Async forms and material master requests | **Fixed:** ignore stale response after form change/close, including Bootstrap opening-animation race |
| CSV export risk | **Fixed:** spreadsheet-formula text escaped without changing numerical amount cells |
| Purchase/RA issue financial figures | **Improved:** invoice previews/financial detail, irreversible Receive confirmation with actual invoice context |
| Opening Stock, Adjustment, Site Issues | **Improved:** previews for monetary total, book vs physical variance, and remaining stock |
| Purchase Return and Sales Credit Note | **Fixed:** direct eligible-invoice selection from registers; **improved:** live supplier credit and after-credit due previews |
| Customer Receipts | **Fixed:** direct creation from register using existing issued RA bill / cash-bank receipt path |
| Internal Transfers | **Fixed:** direct register entry via source-account selection, using the existing posting path |
| Customer/Supplier Ledger, Day Book | **Improved:** in-register party/account selection filters |
| Cash/Bank detail and project history | **Improved:** bank reconciliation context link, project-switch history refresh |
| Material Group/Subgroup/Category/Unit | **Added by user approval:** managed hierarchy and UOM inside the existing Material Master; numeric IDs, preserved legacy stock amounts |

**Still open for a later in-scope UI-only pass:** filter-aware no-data messages;
per-module detail hierarchy and source-transaction drilldowns; some project/site
identity prominence; clearer classification of supplier payment stages; a
step-by-step visual grouping for Bank Reconciliation; distinct all-time vs
date-filtered GST/TDS summary labels; transfer before/after balance preview;
and mobile assistive-technology/touch acceptance. These remain **not signed off**
by the passing functional E2E suite.

This update does **not** authorize new BOQ, scheduling, subcontractor or
independent accounting modules. Continue only on `development`; `main`
and the frozen scope remain unchanged.

## Follow-up UI-only pass — 22 November 2026

- Supplier payment detail explains the distinction between **recorded**, **funded** and **reversed** payments. No settlement or Cash/Bank postings were changed.
- Internal transfer drawer previews source/destination book balances before/after the entered amount, using cents to avoid decimal display drift; server checks remain authoritative.
- GST/TDS separates **filtered invoice tax totals** from **all-time** adjustments and withheld TDS, and names the active filters.
- Bank Reconciliation now explains its existing four-step sequence without creating any new posting actions.
- Legacy material unit editing now communicates immutable posted-stock units and the absence of automatic unit conversion.
- Latest Actions on `f320471` failed before any job steps, including on a rerun; code-level test results from those attempts are unavailable. Do not mark this pass fully CI verified until a runner executes it.


## Follow-up navigation and record readability — 22 November 2026

- Generic record detail now separates **identity/record facts**, **monetary figures** and **status** into readable headings instead of one undifferentiated grid. Site detail explicitly names its parent project.
- Purchase History, Purchase Returns, Purchase Payments, Sales History, Sales Credit Notes and Customer Receipts now offer **Find source invoice**, using the existing Purchase/RA register search endpoint. This locates possible matching records, not an unverified direct ID relationship; users confirm the matching document.
- Report empty states now distinguish missing records from active search/date/status/**project** filters, with a clear-filters action that also resets the project selector.
- Mobile navigation traps Tab and Shift+Tab within the open sidebar, while retaining Escape and focus return. Screen-reader and real-device usability still require manual acceptance.
- Backend contracts, financial amounts, transaction posting logic and role permissions unchanged.

## Site-wise stock and historical purchase filters — 22 November 2026

- Stock Valuation now offers project, site and material filters and exposes existing per-material reorder thresholds (not a new site-specific policy). Each result is derived from existing opening, receipts, returns, adjustments and issues.
- Purchase History exposes supplier, site and material filters already supported by its API, alongside existing dates/search.
- Site detail links to its scoped valuation; changing project clears a stale site filter.
- Valuation displays a transparently labeled **current-page subtotal**, not a misleading grand total for a paginated site.

## Supplier payment entry — 22 November 2026

The existing Purchase Payments screen now offers **Record payment** for Admin/Accountant, selecting a received invoice with outstanding payable. It reuses the existing supplier payment form and API. Recording the payment still does **not** debit a Cash/Bank account: explicit funding remains the existing second step. Other roles remain read-only.

## Invoice previews and reconciliation filtering — 22 November 2026

- Purchase draft shows each line amount and flags duplicate material choices before submission (server validation retained). RA draft shows measured line amounts.
- Customer receipt previews account balance before/after and invoice due after recording, using two-decimal cents; server postings remain authoritative.
- Bank Reconciliation exposes the existing `unmatchedOnly` API parameter via a UI toggle, while bank-wide summary figures remain unchanged.

## Sales history and ledger navigation — 22 November 2026

- Sales History list now displays issued, credited, collected and due amounts in separate columns, derived from existing issued RA data; no sales amount is changed or recalculated on the backend.
- Cash/Bank account details link directly to that account's existing Day Book filter; Supplier Ledger entries offer source purchase-invoice search, not an unverified exact document match.

## Supplier return site availability and CSV read-before-import — 22 November 2026

- Purchase Return checks real site/material on-hand quantity before allowing a return. Form caps at the smaller of invoice returnable quantity and currently available site stock; the backend still applies full concurrency and payable validations.
- Bank statement CSV selection now displays a local parse-only preview of line count, incoming and outgoing totals before the existing import action; the server remains responsible for duplicate/transaction validation.
\n## Filtered reporting and account navigation — 22 November 2026\n\n- Fixed an actual navigation regression: Cash/Bank record → **View account Day Book** now carries its selected account through the route change. Browser E2E asserts the account-scoped GET request and selected account.\n- **Export filtered CSV** now walks all API pages (100 at a time) using the same filters as the on-screen table. It checks response pagination, stops on changed report filters/screen, retains the Excel-formula CSV escaping, and never quietly exports only the visible page.\n- Stock Valuation has an **on-demand all-filtered-pages stock value** calculation using existing read-only stock balance API and current site/material/project filters. The original current-page subtotal stays explicit; the all-pages amount is calculated only on request, not via a new server aggregate or posting module.\n- Still pending: manual desktop/mobile visual/accessibility acceptance, and exact-ID drilldowns for reports without linked source IDs.\n