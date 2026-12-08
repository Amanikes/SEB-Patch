# Build and run the SafeExamBrowser.Configuration unit/integration tests.
#
# The test projects are not part of the Release solution build, and the in-box MSBuild
# fallback of tools\build.ps1 cannot parse the namespace-less MSTest 4.x .props files.
# This script therefore uses the MSBuild 17 shipped with the staged .NET SDK and the
# staged net48 reference assemblies, then executes the test assembly via vstest.
#
# The test project embeds UnitTestCert.pfx, which is git-ignored upstream. If it is
# missing, a throw-away self-signed key-exchange certificate is generated locally.
#
#   .\tools\test.ps1
#   .\tools\test.ps1 -Platform x86 -Configuration Debug
#   .\tools\test.ps1 -Filter "FullyQualifiedName~RouteAIntegrationTests"

[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')] [string] $Configuration = 'Release',
    [ValidateSet('x64','x86')]       [string] $Platform = 'x64',
    [string] $Filter
)

$ErrorActionPreference = 'Stop'
$root    = Split-Path -Parent $PSScriptRoot
$dotnet  = Join-Path $PSScriptRoot 'dotnet\dotnet.exe'
$project = Join-Path $root 'SafeExamBrowser.Configuration.UnitTests\SafeExamBrowser.Configuration.UnitTests.csproj'
$pfx     = Join-Path $root 'SafeExamBrowser.Configuration.UnitTests\UnitTestCert.pfx'

if (-not (Test-Path -LiteralPath $dotnet)) {
    throw "Staged .NET SDK missing at '$dotnet'."
}

if (-not (Test-Path -LiteralPath $pfx)) {
    Write-Host "--- generating local $([IO.Path]::GetFileName($pfx)) (git-ignored) ---"
    $cert = New-SelfSignedCertificate -Subject 'CN=Unit Test Certificate' -KeyAlgorithm RSA -KeyLength 2048 `
        -KeyExportPolicy Exportable -KeySpec KeyExchange -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(10)
    [IO.File]::WriteAllBytes($pfx, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, ''))
    Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
}

$refPackage = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'pkgs') -Directory -Filter 'Microsoft.NETFramework.ReferenceAssemblies.net48.*' |
    Sort-Object Name | Select-Object -Last 1
if (-not $refPackage) {
    throw "net48 reference assemblies missing under tools\pkgs."
}
$refRoot = Join-Path $refPackage.FullName 'build'

Write-Host '--- msbuild ---'
& $dotnet msbuild $project /nologo /verbosity:minimal /t:Build `
    "/p:Configuration=$Configuration" "/p:Platform=$Platform" '/p:LangVersion=latest' "/p:TargetFrameworkRootPath=$refRoot\"
if ($LASTEXITCODE -ne 0) {
    throw "Test project build failed ($LASTEXITCODE)."
}

$bin  = Join-Path $root "SafeExamBrowser.Configuration.UnitTests\bin\$Platform\$Configuration"
$dll  = Join-Path $bin 'SafeExamBrowser.Configuration.UnitTests.dll'
$vstest = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'dotnet\sdk') -Directory |
    Sort-Object Name | Select-Object -Last 1 |
    ForEach-Object { Join-Path $_.FullName 'vstest.console.dll' }
if (-not (Test-Path -LiteralPath $vstest)) {
    throw "vstest.console.dll missing in the staged .NET SDK."
}

Write-Host '--- vstest ---'
$vstestArgs = @($dll, "/TestAdapterPath:$bin")
if ($Filter) {
    $vstestArgs += "/TestCaseFilter:$Filter"
}

& $dotnet exec $vstest @vstestArgs
exit $LASTEXITCODE
