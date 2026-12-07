# Restore NuGet packages and build the SEB solution.
#
# Two toolchains, auto-detected:
#   1. Visual Studio MSBuild (preferred; via vswhere) if Build Tools is installed.
#   2. Fallback with no admin: the in-box .NET Framework MSBuild (4.8 engine) driven with
#      the Roslyn toolset (Microsoft.Net.Compilers.Toolset) and the net48 reference
#      assemblies package. Everything lives under tools\pkgs, so no VS / no admin needed.
#
# WiX 3.14.1 is staged portably in tools\wix (bin\ layout) for Setup.wixproj / SetupBundle.
#
#   .\tools\build.ps1 -Configuration Release -Platform x64
#   .\tools\build.ps1 -Configuration Debug  -Platform x86
#   .\tools\build.ps1 -Target 'SafeExamBrowser.Configuration\SafeExamBrowser.Configuration.csproj'
#   .\tools\build.ps1 -SkipRestore

[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')] [string] $Configuration = 'Release',
    [ValidateSet('x64','x86')]       [string] $Platform = 'x64',
    [string] $Target,
    [switch] $SkipRestore
)

$ErrorActionPreference = 'Stop'
$root  = Split-Path -Parent $PSScriptRoot
$nuget = Join-Path $PSScriptRoot 'nuget.exe'
$wix   = Join-Path $PSScriptRoot 'wix'
$sln   = Join-Path $root 'SafeExamBrowser.sln'

function Get-ShortPath([string] $path) {
    $s = cmd /c "for %A in (`"$path`") do @echo %~sA"
    if ($s) { return $s.Trim() } else { return $path }
}

# --- toolchain selection -------------------------------------------------------------
$msbuild    = $null
$useRoslyn  = $false
$vswhere    = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'

if (Test-Path -LiteralPath $vswhere) {
    $msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' |
        Select-Object -First 1
}

if (-not $msbuild) {
    $msbuild = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe'
    if (-not (Test-Path -LiteralPath $msbuild)) {
        throw "No MSBuild available. Install VS 2022 Build Tools (tools\install-vs.ps1) - the in-box engine is missing too."
    }
    $useRoslyn = $true

    $pkgs   = Join-Path $PSScriptRoot 'pkgs'
    $roslyn = Get-ChildItem -LiteralPath $pkgs -Directory -Filter 'Microsoft.Net.Compilers.Toolset.*' |
        Sort-Object Name | Select-Object -Last 1
    $refpkg = Get-ChildItem -LiteralPath $pkgs -Directory -Filter 'Microsoft.NETFramework.ReferenceAssemblies.net48.*' |
        Sort-Object Name | Select-Object -Last 1
    if (-not $roslyn -or -not $refpkg) {
        throw "Roslyn / net48 reference packages missing under $pkgs. Re-stage tools\pkgs."
    }

    $cscPath = Get-ShortPath (Join-Path $roslyn.FullName 'tasks\net472')
    $refRoot = Get-ShortPath (Join-Path $refpkg.FullName 'build')
}

# Short paths keep shell steps (heat/git in the WiX projects) space-free.
if ($useRoslyn) {
    $sln     = Get-ShortPath $sln
    $buildPath = Join-Path $PSScriptRoot 'wix'
    $wixRoot = Get-ShortPath $buildPath
}
else {
    $wixRoot = $wix
}

# The wixproj expands "$(WIX)bin\heat.exe", so WIX must keep its trailing slash.
$env:WIX = "$wixRoot\"

Write-Host "MSBuild : $msbuild"
Write-Host "WIX     : $wixRoot"
Write-Host "Config  : $Configuration|$Platform"
Write-Host ("Toolchain: " + $(if ($useRoslyn) { 'in-box MSBuild + Roslyn (no admin)' } else { 'Visual Studio MSBuild' }))
Write-Host ''

# --- restore -------------------------------------------------------------------------
if (-not $SkipRestore) {
    Write-Host '--- nuget restore ---'
    & $nuget restore (Join-Path $root 'SafeExamBrowser.sln') -NonInteractive
    if ($LASTEXITCODE -ne 0) { throw "NuGet restore failed ($LASTEXITCODE)." }
}

# --- build ---------------------------------------------------------------------------
if ($Target) {
    $resolved = if ([System.IO.Path]::IsPathRooted($Target)) { $Target } else { Join-Path $root $Target }
    if ($useRoslyn) { $resolved = Get-ShortPath $resolved }
    $buildTarget = $resolved
}
else {
    $buildTarget = $sln
}

$msbuildArgs = @(
    $buildTarget,
    '/m', '/nologo', '/verbosity:minimal', '/t:Build',
    "/p:Configuration=$Configuration",
    "/p:Platform=$Platform",
    '/p:LangVersion=latest',
    "/p:WixTargetsPath=$wixRoot\bin\wix.targets",
    "/p:WixToolPath=$wixRoot\bin",
    "/p:WixExtDir=$wixRoot\bin",
    "/p:WixInstallPath=$wixRoot\bin"
)

if ($useRoslyn) {
    $msbuildArgs += '/toolsversion:4.0'
    $msbuildArgs += "/p:TargetFrameworkRootPath=$refRoot\"
    $msbuildArgs += "/p:CscToolPath=$cscPath"
    $msbuildArgs += '/p:CscToolExe=csc.exe'

    # SystemComponents is the only PackageReference project and the in-box engine
    # cannot resolve those assets. Supply NAudio / WinRT contracts explicitly.
    $shim = Get-ShortPath (Join-Path $PSScriptRoot 'legacy-package-refs.targets')
    $msbuildArgs += "/p:CustomAfterMicrosoftCommonTargets=$shim"
}

Write-Host '--- msbuild ---'
& $msbuild @msbuildArgs
$code = $LASTEXITCODE

Write-Host ''
Write-Host "Build exited with $code"
exit $code
