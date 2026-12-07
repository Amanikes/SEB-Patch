# Verifies that a Route A build embeds the official SEB identity.
#
# The browser exam key (BEK) is HMACSHA256(salt, certHash + buildVersion + configurationKey).
# Route A pins the official cert SHA-1 and FileVersion and forces the managed fallback, so a
# patched build must contain those exact strings in SafeExamBrowser.Configuration.dll.
#
#   .\tools\verify-route-a.ps1
#   .\tools\verify-route-a.ps1 -Configuration Debug -Platform x86

[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')] [string] $Configuration = 'Release',
    [ValidateSet('x64','x86')]       [string] $Platform = 'x64',
    [string] $ExpectedHash = 'ECAC9DF025F5D208F6190FC4D6F9D329576598C7',
    [string] $ExpectedVersion = '3.10.3.960'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Test-ContainsString([byte[]] $bytes, [string] $text) {
    # Look for the literal as ASCII and as UTF-16LE, the two encodings the compiler may emit.
    $ascii = [System.Text.Encoding]::ASCII.GetBytes($text)
    $utf16 = [System.Text.Encoding]::Unicode.GetBytes($text)

    return (Find-Bytes $bytes $ascii) -or (Find-Bytes $bytes $utf16)
}

function Find-Bytes([byte[]] $haystack, [byte[]] $needle) {
    if ($needle.Length -eq 0 -or $haystack.Length -lt $needle.Length) { return $false }

    $last = $haystack.Length - $needle.Length
    for ($i = 0; $i -le $last; $i++) {
        if ($haystack[$i] -ne $needle[0]) { continue }

        $match = $true
        for ($j = 1; $j -lt $needle.Length; $j++) {
            if ($haystack[$i + $j] -ne $needle[$j]) { $match = $false; break }
        }
        if ($match) { return $true }
    }

    return $false
}

$dll = Join-Path $root "SafeExamBrowser.Configuration\bin\$Platform\$Configuration\SafeExamBrowser.Configuration.dll"
$exe = Join-Path $root "SafeExamBrowser.Runtime\bin\$Platform\$Configuration\SafeExamBrowser.exe"

Write-Host ''
Write-Host 'Route A verification' -ForegroundColor Cyan
Write-Host "  Configuration : $Configuration|$Platform"

if (-not (Test-Path -LiteralPath $dll)) {
    throw "Missing build output: $dll. Run tools\build.ps1 first."
}

$bytes = [System.IO.File]::ReadAllBytes($dll)
$hasHash = Test-ContainsString $bytes $ExpectedHash
$hasVersion = Test-ContainsString $bytes $ExpectedVersion

Write-Host "  Cert SHA-1    : $ExpectedHash  -> $(if ($hasHash) { 'FOUND' } else { 'MISSING' })"
Write-Host "  Build version : $ExpectedVersion  -> $(if ($hasVersion) { 'FOUND' } else { 'MISSING' })"

if (Test-Path -LiteralPath $exe) {
    $vi = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
    Write-Host "  Runtime exe   : $exe"
    Write-Host "  FileVersion   : $($vi.FileVersion)"
}

Write-Host ''

if ($hasHash -and $hasVersion) {
    Write-Host 'OK: patched build carries the official identity.' -ForegroundColor Green
    exit 0
}

Write-Host 'FAIL: pinned identity not found in the compiled assembly.' -ForegroundColor Red
exit 1
