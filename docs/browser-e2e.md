# SR Construction — Browser E2E

The separate `Browser E2E` GitHub workflow runs a **real Chromium browser**, the **Release-published** ASP.NET Core API, SQL Server 2022 and the existing static Bootstrap frontend. It is not a mock API test.

Coverage:
- Invalid credentials are rejected and the workspace stays hidden
- Admin login opens the authenticated project list
- Project and Site are created through the actual Bootstrap forms; SQL records are retrieved through the API
- Logging out hides the workspace; logging back in reloads persisted records
- Mobile navigation can open the Site register with the posted record

The workflow creates an isolated test database and a one-time CI administrator. It does not use production data. It runs separately from Backend CI. A screenshot and backend logs are uploaded on failure.

To run manually, provide a disposable SQL Server connection in `ConnectionStrings__DefaultConnection`, set `Auth__SigningKey` and `SR_ADMIN_*` values, apply EF migrations, initialize the administrator, start the API on port 5055 and serve the frontend on port 5500. Then:

```sh
npm install --no-save --no-package-lock playwright@1.65.1
npx playwright install chromium
node tests/browser/smoke.cjs
```

This is a **smoke suite**, not proof of production readiness. Additional billing/posting UI paths, browser engines, device testing, TLS/IIS hosting, tax, banking and reconciliation still need coverage.

The workflow first applies EF migrations and initializes its CI administrator, then **publishes the API in Release mode** and launches `SRConstruction.Api.dll` from the output directory, preserving its published `appsettings.json`. The test environment sets `ConnectionStrings__DefaultConnection` explicitly, overriding the default LocalDB setting. Real browser writes/reads exercise that configured SQL Server database; this detects broken publish output or database configuration wiring without exposing database details in a public health endpoint.
