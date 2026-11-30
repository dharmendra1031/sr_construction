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
4. Set `ASPNETCORE_ENVIRONMENT=Production`, `AllowedHosts=<your-hostname>`, `ConnectionStrings__DefaultConnection`, and a unique 32+ byte `Auth__SigningKey` in secure server/app-pool configuration. Do not commit or log credentials.
5. Back up the intended SQL Server database and apply EF migrations to **that database only** before the site begins processing new transactions. Never assume the local `appsettings.json` LocalDB value points to production.

If deployed in a virtual directory rather than the site root, test frontend asset URLs and API routing separately; the current shell is intended to be hosted at the site root.

## Release verification

- `https://<your-hostname>/` returns the login page and `/assets/api-client.js` returns JavaScript.
- `https://<your-hostname>/api/health` responds; a nonexistent `/api/*` route returns 404, not the login HTML.
- The browser can authenticate, fetch Projects and create/read a disposable test record using the same HTTPS origin.
- Verify the *effective* SQL Server destination on the IIS host, including environment variables and any IIS-level overrides; compare the database name with the authorized deployment target before any live writes.
- Verify the HTTPS certificate, binding, redirection, application pool identity, SQL permissions, log access, and backup/restore process.

The GitHub Browser E2E verifies Release-published same-origin HTTP hosting on **Linux**, SQL Server 2022, and Chromium. It does **not** test IIS integration, Windows permissions, certificate validation, or HTTPS in a real deployment. Bank reconciliation and GST/TDS are also separate pending work.
