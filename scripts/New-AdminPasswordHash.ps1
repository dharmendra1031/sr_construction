$ErrorActionPreference = 'Stop'
$securePassword = Read-Host 'Initial admin password' -AsSecureString
try {
    $password = [System.Net.NetworkCredential]::new('', $securePassword).Password
    if ($password.Length -lt 10 -or $password -cnotmatch '[a-z]' -or
        $password -cnotmatch '[A-Z]' -or $password -notmatch '[0-9]' -or
        $password -notmatch '[^a-zA-Z0-9]') {
        throw 'Use at least 10 characters with lowercase, uppercase, digit and special characters.'
    }

    # ASP.NET Core Identity V3 header: marker, HMAC-SHA512, 100000 iterations, 16-byte salt.
    $header = [byte[]]@(1, 0, 0, 0, 2, 0, 1, 134, 160, 0, 0, 0, 16)
    $derive = [System.Security.Cryptography.Rfc2898DeriveBytes]::new(
        $password, 16, 100000, [System.Security.Cryptography.HashAlgorithmName]::SHA512
    )
    try {
        [Convert]::ToBase64String([byte[]]($header + $derive.Salt + $derive.GetBytes(32)))
    }
    finally {
        $derive.Dispose()
    }
}
finally {
    $securePassword.Dispose()
    Remove-Variable password -ErrorAction SilentlyContinue
}
