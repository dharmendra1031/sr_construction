# IIS deployment — SR Construction

This is a **deployment checklist**, not proof of a successful Windows/IIS production deployment.
The ASP.NET Core 10 application serves the existing Bootstrap frontend and API from one origin.

## Publish and inspect

On the deployment workstation, run:

```powershell
dotnet publish backend/SRConstruction.Api/SRConstruction.Api.csproj -c Release -o C:\Sites\SRConstruction
```

Check that the publish folder contains `SRConstruction.Api.dll`, `appsettings.json`, `wwwroot/index.html`, `wwwroot/assets/app.js`, and the generated IIS `web.config`.
Verify `wwwroot/assets/vendor/` contains the versioned Bootstrap CSS/JS and Bootstrap Icons CSS/WOFF/WOFF2 files. Test the login page and modal with external internet requests blocked while the local application stays reachable.

Deploy the **publish output**, not the source repository. Never publish a local credentials file into the public `wwwroot` folder.

## Windows IIS host

1. Install the supported .NET 10 ASP.NET Core Hosting Bundle and IIS. Restart IIS after installing the bundle.
2. Create an IIS site at the publish directory with an Application Pool set to **No Managed Code**. Give the app pool identity only the file and SQL permissions needed.
3. Bind the intended hostname with a valid HTTPS certificate. Configure HTTP-to-HTTPS redirection at the IIS edge; check that HTTPS requests remain HTTPS to ASP.NET Core.
4. Set `ASPNETCORE_ENVIRONMENT=Production`, `AllowedHosts=<your-hostname>`, `ConnectionStrings__DefaultConnection` in secure server/app-pool configuration. Do not commit or log credentials. Keep the app pool at one worker process; the API generates a private signing key in memory on startup, so staff must sign in again after recycling.
5. Back up the intended SQL Server database and apply EF migrations to **that database only** before the site begins processing new transactions. Never assume the local `appsettings.json` LocalDB value points to production.

If deployed in a virtual directory rather than the site root, test frontend asset URLs and API routing separately; the current shell is intended to be hosted at the site root.

## Release verification

- `https://<your-hostname>/` returns the login page and `/assets/api-client.js` returns JavaScript.
- `https://<your-hostname>/api/health` responds; a nonexistent `/api/*` route returns 404, not the login HTML.
- The browser can authenticate, fetch Projects and create/read a disposable test record using the same HTTPS origin.
- Verify the *effective* SQL Server destination on the IIS host, including environment variables and any IIS-level overrides; compare the database name with the authorized deployment target before any live writes.
- Verify the HTTPS certificate, binding, redirection, application pool identity, SQL permissions, log access, and backup/restore process.

The GitHub Browser E2E verifies Release-published same-origin HTTP hosting on **Linux**, SQL Server 2022, and Chromium. It does **not** test IIS integration, Windows permissions, certificate validation, or HTTPS in a real deployment. Bank reconciliation and GST/TDS are also separate pending work.

## Backup and restore acceptance (required before release)

- Confirm the authorised SQL Server instance, database and backup location. Take a full database backup with checksum before migrations, and protect the backup using restricted file permissions and encryption appropriate to the host.
- Record the backup date, database name, SQL Server version, migration version, backup location and restore operator in the deployment record. Keep an independently protected copy off the application machine.
- Run RESTORE VERIFYONLY WITH CHECKSUM on the backup, then perform a real restore under a separate database name on an isolated SQL Server using distinct data/log paths. VERIFYONLY alone is not acceptance.
- Run DBCC CHECKDB on the restored database. Connect an isolated application instance to that restored database only, using its own signing key. Check login, project/site stock, posted vouchers, customer/supplier outstanding and cash/bank balances against the pre-backup evidence. Do not post to production during restore testing.
- Record actual restore time and the latest recoverable transaction time. Agree recovery time and recovery point targets with the owner. Never overwrite the live database as a test.
- The existing hard-coded licence expires at 18:00 IST on 30 December 2026. Login and authenticated API access must both stop at expiry. Validate Windows time synchronisation and the configured expiry before deployment. This is an expiry check, not hardware binding or tamper-proof licensing.

No actual backup, restore, IIS installation or production data access is implied by this checklist.
