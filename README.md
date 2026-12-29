# SR Construction

Construction management workspace built with Bootstrap 5.3 and ASP.NET Core 10.

## Purpose

A building-construction company manages projects and sites, purchases material, issues stock to work fronts, bills clients through running-account (RA) bills, and tracks supplier/customer balances. The interface is designed around those workflows rather than generic retail POS screens.

## Screens

| Area | Screens |
| --- | --- |
| Workspace | Overview, Projects, Construction Sites |
| Inventory | Material / Item Master, Opening Stock, Stock Adjustment, Stock Valuation, Site Material Issues |
| Purchase | Supplier Management, Purchase Invoices, Purchase Returns, Purchase Payments, Supplier Outstanding, Purchase History |
| Sales & Billing | Customer Management, Sales Invoices / RA Bills, Credit Notes, Sales History |
| Accounts | Cash Account, Bank Account, Customer Ledger, Supplier Ledger, Day Book, Outstanding Report |

There are 24 navigable screens including Overview, with 20 features from the initial requirements plus Projects, Sites, Material Issues and the Overview.

## Usage

Serve the frontend through an HTTP server at `http://localhost:5500` and run the ASP.NET Core API at `http://localhost:5055`. Bootstrap 5.3.8 (including Popper) and Bootstrap Icons 1.13.1 are vendored under `assets/vendor/` with their font files and upstream MIT notices. The deployed UI needs no internet or npm install; its local API and SQL Server must remain reachable. For local Wi-Fi testing, follow the explicit development-only configuration below.

`assets/data.js` contains screen definitions only, with no sample business records. Live screens cover construction masters, site inventory, supplier purchasing/returns/payments and RA measurement drafts. Unimplemented customer accounting and ledger modules show an unavailable state.

Included frontend interactions:
- Numeric project selection, server search, status filters and pagination for live masters
- Master record details, form validation and role-aware updates
- CSV export of the current live results page
- Responsive sidebar and mobile layouts

Master, inventory, purchase and RA draft forms save through authenticated backend APIs. Certified billing and cash/bank ledger posting are not available.

## Files

- `index.html` — app shell and Bootstrap imports
- `assets/logo.svg` — SR Construction brand artwork
- `assets/app.css` — enterprise styling and responsive layout
- `assets/data.js` — screen definitions without transaction data
- `assets/app.js` — routing, rendering and frontend interactions

Keep future work minimal: introduce backend services only when required and use numeric auto-increment IDs. Avoid UUID/GUID IDs and duplicate models.

## ASP.NET Core backend — foundation

The initial backend is in `backend/SRConstruction.Api`. It uses **ASP.NET Core 10**, EF Core 10, and **SQL Server** with integer `IDENTITY(1,1)` primary keys.

Current backend scope:

- `/api/projects` — project list, detail, create, update and activate/deactivate
- `/api/sites` — sites linked to a project, including project-state validation
- `/api/materials` — construction material master; name, unit and category (rates entered on purchase invoices)
- `/api/health` — process availability only, not a database-health probe

For each master: `GET` list and `GET /{id}`, `POST`, `PUT /{id}` and `PATCH /{id}/status`. Lists support pagination and relevant search filters. Duplicate codes and invalid data are rejected.

No sample rows are inserted into SQL Server. The frontend was connected to authenticated APIs in Phase 4 while retaining Bootstrap styling.

### Current client workflow

New RA bills and sales invoices are retired from daily use. Existing billing records and their settlement history are retained; no historical data is deleted. Record customer Cash In / Cash Out directly in Customer Ledger, optionally linked to that customer's project. New supplier payments must select a paying Cash/Bank account; old unfunded vouchers remain available for correction. The isolated Testing environment retains historical transaction creation solely for the existing regression fixtures; do not deploy Testing against a client database.

### Local setup (Windows)

Requirements: .NET 10 SDK and SQL Server LocalDB or SQL Server Express. The default connection string targets `(localdb)\\MSSQLLocalDB`. For another instance, set the `ConnectionStrings__DefaultConnection` environment variable (do not commit credentials).

```powershell
dotnet restore SRConstruction.slnx
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet ef database update --project backend/SRConstruction.Api
dotnet run --project backend/SRConstruction.Api
```

API: `http://localhost:5055/api/health`. Example requests are in `backend/SRConstruction.Api/SRConstruction.Api.http`.

For an existing database with unlinked projects, back it up and migrate through
`20261201000100_LinkProjectCustomer` first. Start the API and frontend against that
database, sign in as an administrator, and open **Projects → Resolve unlinked projects**.
Review the previous client and any issued RA bill customer, then confirm each project link.
At zero pending projects, run `dotnet ef database update --project backend/SRConstruction.Api`
against the same database to finish the upgrade.

To run the automated API tests:

```powershell
dotnet test SRConstruction.slnx
```

Tests use an in-memory SQLite database; **SQL Server integration has not yet been verified**. The `Migrations` folder contains the initial SQL Server schema migration.

### Current limitations

This project is **not production-ready**. Authentication, stock posting, purchasing and RA measurement drafts have been added after the foundation increment. Browser E2E, production security/deployment hardening, certified RA billing and balanced cash/bank ledgers are still incomplete. Do not expose unverified write endpoints publicly.

## Staff authentication — Phase 2

The existing master APIs now require a valid access token. Authentication uses ASP.NET Core Identity password hashing, numeric user IDs, and a short-lived signed bearer token. Access is checked by user role; logout, role changes and account deactivation revoke existing tokens through the Identity security stamp.

Roles: `Admin`, `ProjectManager`, `StoreKeeper`, `Accountant`, `Viewer`. Every authenticated user can read masters. Projects and sites can be edited by Admin/ProjectManager. Materials can be edited by Admin/ProjectManager/StoreKeeper. Only Admin can create or change staff accounts.

### Set up locally

After pulling the latest code, apply the database migration:

```powershell
dotnet restore SRConstruction.slnx
dotnet ef database update --project backend/SRConstruction.Api
```

Create the first administrator **once**, with values supplied locally (not in Git):

```powershell
$env:SR_ADMIN_EMAIL="your-admin-email@example.com"
$env:SR_ADMIN_NAME="Administrator"
$env:SR_ADMIN_PASSWORD="<choose-a-strong-password>"
dotnet run --project backend/SRConstruction.Api -- --init-admin
Remove-Item Env:SR_ADMIN_PASSWORD
```

The API creates a cryptographically random signing key at startup. No signing-key setup is required. Restarting a single-server deployment invalidates existing access tokens; staff sign in again.

POST `/api/auth/login` with `email` and `password` to receive `accessToken`. Use `Authorization: Bearer <token>` for other API requests. `GET /api/auth/me` shows the active user, and `POST /api/auth/logout` revokes their sessions. Admin-only `/api/users` creates and manages staff.

The Bootstrap frontend now uses authenticated API calls and in-memory tokens. Browser refresh requires a new login. Do not deploy over plain HTTP; enable HTTPS for production. No registration or default administrator password is included in the application.

### Backend status

The CI suite tests access control and master data with SQLite, not a live SQL Server instance. The first phase's master APIs and UI remain otherwise unchanged.

## Supplier master — Phase 3 increment

A supplier master endpoint is now available: `GET/POST /api/suppliers`, `GET/PUT /api/suppliers/{id}` and `PATCH /api/suppliers/{id}/status`.

A supplier stores `Id` (numeric identity), code, name, contact name, phone, city and active state. Only Admin and Accountant can create or change supplier records; authenticated users can read. Supplier **outstanding is not stored in the master**: until financial ledger transactions exist, API `outstandingBalance` is `null`, not a fictional zero. The frontend adapter maps that to the current screen's `balance` field without allowing users to post their own balance.

The `AddSupplierMaster` migration must be applied locally with `dotnet ef database update --project backend/SRConstruction.Api`. Production UI integration is still pending login and API wiring.

## Phase 4 — Live master frontend

Serve the frontend over HTTP on `http://localhost:5500` (not `file://`), and run the API at `http://localhost:5055`.
For other hosts, the browser uses same-origin `/api/*` routes; configure the hosting reverse proxy accordingly.
Apply all migrations and create the first administrator using the local-only setup above before signing in.

The staff login uses an **in-memory access token**: refreshing the browser requires signing in again.
Projects, Sites, Materials and Suppliers now read/write live SQL records with server pagination, search,
status filter, role-aware create/edit/activate/deactivate and proper numeric `projectId` selection for sites.
The server still authorizes every change. API errors are displayed without substituting sample records.
CSV export covers the current results page. Unimplemented screens remain unavailable rather than displaying fake financial data; inventory, purchase and RA draft screens were subsequently connected.

The frontend is not yet ready for deployment: run end-to-end tests against a real SQL Server,
configure HTTPS and hosting, and complete the remaining construction transaction modules.

### Phase 5 — purchase receiving and payments (development branch)

Apply latest EF Core migrations in a local SQL Server test environment before using the new endpoints. The Purchase Invoice form saves a draft; a separate Admin/StoreKeeper action receives the entire invoice into site stock exactly once. Admin/Accountant can then record partial supplier payments; outstanding is derived only from received invoices less recorded allocations. The cash/bank ledgers, taxes, returns, partial receiving, and external payment reconciliation have **not** been implemented. This is not yet a production-ready accounting release.

### Current development status and SQL verification

- Phase 5: stock opening, issues, adjustments and site balances; full purchase receipts; supplier returns; partial payment allocations and outstanding; RA measurement drafts.
- RA drafts are **not** certified invoices and do not post customer receivables. Purchase payments are **not** reconciled cash/bank journal entries. GST/TDS, credit notes, account ledgers and approval controls remain outstanding.
- The `sqlserver-integration` GitHub Actions job starts SQL Server 2022, applies EF Core migrations and runs authenticated posting tests, including concurrent Material Issue requests and stock/payable checks. SQLite tests remain in the normal backend job.
- Browser E2E, production IIS/HTTPS and real bank reconciliation still require verification before release.

### Local Wi-Fi frontend testing (development only)

The frontend at `http://<PC-LAN-IP>:5500` calls `http://<PC-LAN-IP>:5055`. The API must bind to the LAN interface, accept that host, and allow the **exact** frontend origin through development CORS. The default `launchSettings.json` still binds to localhost; it is intentionally not a LAN/public profile.

On the development PC, replace `192.168.1.25` with the machine's actual LAN IPv4 address:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:AllowedHosts = "localhost;127.0.0.1;192.168.1.25"
$env:LocalFrontendOrigin = "http://192.168.1.25:5500"
dotnet run --no-launch-profile --project backend/SRConstruction.Api -- --urls http://0.0.0.0:5055
```

Run the frontend server bound to the PC's LAN interface on port 5500, and allow **only the trusted LAN** through the Windows firewall on ports 5500 and 5055. Use `http://192.168.1.25:5500` on another device on the same Wi-Fi network. You may also need `ConnectionStrings__DefaultConnection` for the PC's SQL Server instance. Do not commit personal connection strings or signing keys.

**Security:** This is HTTP developer testing, not a production deployment. HTTP exposes login credentials and access tokens to anyone who can intercept local traffic. Use a trusted private network only; for real users deploy both the frontend and API over HTTPS, preferably under the same origin. Do not open development ports to the internet. The `AllowedHosts` setting and `LocalFrontendOrigin` are independent: both must be configured for local LAN use.

### Optional GST/TDS workspace

The default client release keeps tax screens hidden. To restore the existing tax register, invoice review buttons and GST/TDS adjustment forms, set `const taxEnabled = true;` in `assets/data.js`, republish the frontend and refresh the browser (clear cached assets if necessary). Set it to `false` to hide them again. No database migration or deletion is required. This is a presentation setting, not an API authorization switch: existing server permissions, stored tax records and financial calculations remain unchanged. Use statutory tax workflows as required; the simplified workspace is not a substitute for tax compliance.

### Simplified client navigation

Bank reconciliation is optional and OFF by default. Change `const bankReconciliationEnabled = true;` in `assets/data.js` and republish to restore the menu, bank account action and existing matching/import screens. No schema or API change. Tax has its independent existing flag. These switches control frontend presentation only, not API authorization.

Material Settings groups the four existing classification and UOM screens. Purchase and Sales registers each retain their History tab. Outstanding Report includes All parties and Supplier summary tabs. Site Stock is the existing valuation screen with its existing filters and calculations. Old history and catalog URLs remain valid.
