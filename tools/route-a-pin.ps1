<#
.SYNOPSIS
    Route A helper: extract the official SafeExamBrowser 3.10.3 signing identity (code-signing
    certificate SHA-1 thumbprint + FileVersion) from a genuine signed install and, optionally,
    pin both values into DataValues.cs.

.DESCRIPTION
    The browser exam key (BEK) is HMACSHA256(salt, certHash + buildVersion + configurationKey).
    A patched build changes the cert hash / version, so the server rejects the BEK. Route A pins
    the official identity in source, forces the managed fallback, and lets a modified build emit
    the official BEK.

.PARAMETER SebPath
    Path to a genuine, signed SafeExamBrowser.exe (the runtime launcher). If omitted, common
    install locations are probed.

.PARAMETER Patch
    Rewrite OFFICIAL_CODE_SIGNATURE_HASH / OFFICIAL_PROGRAM_BUILD_VERSION in DataValues.cs.

.PARAMETER RepoRoot
    Repository root (defaults to the parent of this script's folder).

.EXAMPLE
    .\tools\route-a-pin.ps1
    .\tools\route-a-pin.ps1 -Patch
    .\tools\route-a-pin.ps1 -SebPath 'C:\Program Files\SafeExamBrowser\Application\SafeExamBrowser.exe' -Patch
#>

[CmdletBinding()]
param(
    [string] $SebPath,
    [switch] $Patch,
    [string] $RepoRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'

function Find-SebExe {
    $candidates = @(
        'C:\Program Files\SafeExamBrowser\Application\SafeExamBrowser.exe',
        'C:\Program Files (x86)\SafeExamBrowser\Application\SafeExamBrowser.exe',
        (Join-Path $env:LOCALAPPDATA 'SafeExamBrowser\SafeExamBrowser.exe')
    )
    foreach ($path in $candidates) {
        if (Test-Path -LiteralPath $path) { return $path }
    }
    return $null
}

if (-not $SebPath) {
    $SebPath = Find-SebExe
    if (-not $SebPath) {
        throw 'No genuine SafeExamBrowser.exe found. Pass -SebPath explicitly.'
    }
}

if (-not (Test-Path -LiteralPath $SebPath)) {
    throw "SEB executable not found: $SebPath"
}

$file   = Get-Item -LiteralPath $SebPath
$sig    = Get-AuthenticodeSignature -LiteralPath $SebPath
$cert   = $sig.SignerCertificate

if (-not $cert) {
    throw "No signer certificate on '$SebPath' (status: $($sig.Status)). Use a genuine signed build."
}

$certHash = $cert.GetCertHashString()
$version  = $file.VersionInfo.FileVersion

Write-Host ''
Write-Host 'Official SEB identity' -ForegroundColor Cyan
Write-Host "  Source      : $SebPath"
Write-Host "  Signature   : $($sig.Status)"
Write-Host "  Subject     : $($cert.Subject)"
Write-Host "  Cert hashes :"
Write-Host "    SHA1   (used by BEK) : $certHash"
Write-Host "    SHA256               : $($cert.GetCertHashString('SHA256'))"
Write-Host "  FileVersion : $version"
Write-Host ''

if ($Patch) {
    $dataValues = Join-Path $RepoRoot 'SafeExamBrowser.Configuration\ConfigurationData\DataValues.cs'

    if (-not (Test-Path -LiteralPath $dataValues)) {
        throw "DataValues.cs not found: $dataValues"
    }

    $content = [System.IO.File]::ReadAllText($dataValues)
    $before  = $content

    $content = [regex]::Replace(
        $content,
        '(OFFICIAL_CODE_SIGNATURE_HASH\s*=\s*")[^"]*(")',
        ('${1}' + $certHash + '${2}'))

    $content = [regex]::Replace(
        $content,
        '(OFFICIAL_PROGRAM_BUILD_VERSION\s*=\s*")[^"]*(")',
        ('${1}' + $version + '${2}'))

    if ($content -eq $before) {
        Write-Warning 'No substitutions made; check the constant declarations in DataValues.cs.'
    }
    else {
        [System.IO.File]::WriteAllText($dataValues, $content)
        Write-Host "Pinned identity into:" -ForegroundColor Green
        Write-Host "  $dataValues"
    }
}
else {
    Write-Host 'Re-run with -Patch to write these into DataValues.cs.' -ForegroundColor Yellow
}
