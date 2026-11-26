# SR Construction — licensed Windows deployment (pilot)

This is a Windows pilot, not production certification. The normal net10.0 build
remains available for existing Linux tests; never distribute that unlicensed
build. The Windows publish requires SRLicensedBuild=true and an owner public
PEM. No legacy License Manager or private issuer key is required on the client.

## 1. Owner workstation

On a trusted Windows computer build the separate standalone
[Dharmu.Security.LicenseTool](https://github.com/dharmendra1031/Dharmu.Security/blob/development/docs/private-license-tool.md).
If there is no existing issuer, initialize it once. Do not replace an existing
issuer. Example with TPM (omit --tpm consistently if using software CNG):

```powershell
.\Dharmu.Security.LicenseTool.exe init C:\Owner\issuer-public.pem --tpm
```

Only export the public PEM from the trusted owner machine. Verify its identity
against the owner's records. The pilot pins issuer-v1 and ECDSA P-256.
The private key and authoritative ledger never leave the owner workstation.

## 2. Publish SR Construction

Use a clean output directory, the .NET 10 SDK and the approved NuGet.org feed.
From the SR Construction repository root on Windows:

```powershell
$publicKey = 'C:\Owner\issuer-public.pem'
$pem = Get-Content -LiteralPath $publicKey -Raw
if ($pem -notmatch '\A\s*-----BEGIN PUBLIC KEY-----\s+[A-Za-z0-9+/=\s]+-----END PUBLIC KEY-----\s*\z') {
    throw 'Supply only the verified public PEM, not a private key.'
}
$out = 'C:\Deploy\SRConstruction-Licensed'
if (Test-Path $out) { throw 'Use a new, empty output location.' }
dotnet publish backend/SRConstruction.Api/SRConstruction.Api.csproj -c Release -r win-x64 --self-contained false -p:SRLicensedBuild=true "-p:SRIssuerPublicKey=$publicKey" -o $out
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
```

Verify that all three Dharmu.Security runtime DLLs are present, the public key
is embedded, no issuer tool/private key/ledger is included, and the application
actually rejects requests without a license. The public PEM input is not a
runtime setting. Never distribute an unlicensed Linux/test publish or a failed
or partially populated output directory.

## 3. Customer Windows server

Install .NET 10 Hosting Bundle/IIS and SQL Server as appropriate. Deploy the
licensed output, configure existing database/JWT settings securely, use HTTPS,
apply normal migrations and initialize the administrator. Use the separate
DeviceTool on the customer server to provision CNG keys (including the
decryption key); use --tpm only if using TPM and set
Licensing__RequireTpmDeviceIdentity=true consistently for that installation.
The owner-only LicenseTool must not be sent.

Create %ProgramData%\SRConstruction\License. Grant only the required license
read, runtime state write and device-key permissions to the IIS application
pool identity. Preserve this directory and sidecars across upgrades.
Do not put it in wwwroot. Do not reset runtime state on renewal.

Start the application and open GET /license/activate directly in the browser.
The standalone activation and renewal instructions page links to the real signed
request endpoint GET /license/activation-request. GET /api/health remains
available. All other protected routes, including the static application, are
gated. The application root still returns HTTP 403 without a valid licence;
there is no automatic redirect or live licence status display yet. Use a local
administrator to install the signed file; browser-based file upload is not
implemented.

## 4. First activation

Transfer the signed activation request to the trusted owner workstation.
Example (customer ID 1, product ID 1, 365 days; verify the actual entitlement):

```powershell
.\Dharmu.Security.LicenseTool.exe issue C:\Owner\Ledger C:\Owner\activation.json SR_CONSTRUCTION 1 1 365 --tpm
```

Copy the resulting current .lic file (not the ledger itself) to the customer.
Stop/recycle the app as appropriate and install it as
%ProgramData%\SRConstruction\License\license.lic. Restart and verify normal
login/role checks and licensed operations.

## 5. Renewal after expiry

Use the original license ID and authoritative ledger on the owner workstation:

```powershell
.\Dharmu.Security.LicenseTool.exe renew C:\Owner\Ledger <license-id> 365 --tpm
```

Use the same issuer provider as the original. Transfer the latest signed .lic
revision to the customer, stop the application, replace only license.lic and
restart. Preserve the device keys, runtime.state, lock, initialized sidecar,
database and publish files. Verify protected requests work again and older
revisions are rejected. No new publish or database migration is needed solely
for renewal. Revoked IDs cannot be renewed.

## 6. Acceptance gates (not yet verified in this project)

- Existing backend and browser CI pass.
- Restore published 0.2.0 packages from NuGet.org and build the licensed target
  on Windows with a disposable test issuer, then use the real owner public key
  only for approved deployment.
- Test no license, wrong product/machine, invalid signature, valid license,
  expired license, renewal, stale revision and revocation. Check that only
  intended GET/HEAD endpoints bypass licensing and JWT/role checks remain.
- Test IIS permissions, physical second-machine copy rejection, restart,
  state preservation, expiry recovery and real transaction latency.
- Agree and verify data export/backup policy before enforcing expiry in production.

Current 0.2.0 middleware rejects protected requests with HTTP 403 on expiry.
Expiry warnings, seven-day grace, read-only access and browser-based licence
installation are NOT implemented here. The standalone instructions page is
implemented in source but not yet runtime-tested. Advanced functions require a
separately tested library release and application integration. Do not weaken the existing middleware to
simulate them. Protected database connection-string migration is also a separate
step; existing SQL configuration is unchanged. This pilot must not be deployed
to a live customer until acceptance is complete.
