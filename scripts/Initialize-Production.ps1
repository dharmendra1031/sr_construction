[CmdletBinding()]
param(
    [string]$PublishPath = 'C:\Sites\SRConstruction',
    [switch]$SkipAdmin,
    [string]$SeedSqlPath
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($env:ConnectionStrings__DefaultConnection)) {
    throw 'Set ConnectionStrings__DefaultConnection for the intended production database in this PowerShell session.'
}

$app = (Resolve-Path -LiteralPath (Join-Path $PublishPath 'SRConstruction.Api.dll')).ProviderPath
if ($SeedSqlPath) {
    $seedFile = Get-Item -LiteralPath $SeedSqlPath
    if ($seedFile.PSIsContainer -or $seedFile.Extension -ne '.sql') {
        throw 'SeedSqlPath must point to a SQL file.'
    }
    Import-Module SqlServer
}
$previousEnvironment = $env:DOTNET_ENVIRONMENT
$previousAspNetEnvironment = $env:ASPNETCORE_ENVIRONMENT

Push-Location -LiteralPath (Split-Path -Parent $app)
try {
    $env:DOTNET_ENVIRONMENT = 'Production'
    $env:ASPNETCORE_ENVIRONMENT = 'Production'

    & dotnet $app --migrate-database
    if ($LASTEXITCODE -ne 0) {
        throw "Database migration failed with exit code $LASTEXITCODE."
    }

    if (-not $SkipAdmin) {
        $env:SR_ADMIN_EMAIL = (Read-Host 'Initial admin email').Trim()
        $env:SR_ADMIN_NAME = (Read-Host 'Initial admin full name').Trim()
        $password = Read-Host 'Initial admin password' -AsSecureString
        try {
            $env:SR_ADMIN_PASSWORD = [System.Net.NetworkCredential]::new('', $password).Password
            & dotnet $app --init-admin
            if ($LASTEXITCODE -ne 0) {
                throw "Initial admin setup failed with exit code $LASTEXITCODE."
            }
        }
        finally {
            $password.Dispose()
            Remove-Item Env:SR_ADMIN_EMAIL, Env:SR_ADMIN_NAME, Env:SR_ADMIN_PASSWORD -ErrorAction SilentlyContinue
        }
    }

    if ($SeedSqlPath) {
        Invoke-Sqlcmd -ConnectionString $env:ConnectionStrings__DefaultConnection `
            -InputFile $seedFile.FullName -DisableCommands -DisableVariables -AbortOnError
    }
}
finally {
    $env:DOTNET_ENVIRONMENT = $previousEnvironment
    $env:ASPNETCORE_ENVIRONMENT = $previousAspNetEnvironment
    Pop-Location
}
