# One-shot elevated install of the SEB build toolchain.
# Right-click -> Run with PowerShell as Administrator, or run from an elevated prompt:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\install-vs.ps1
#
# Installs Visual Studio 2022 Build Tools (.NET desktop workload + .NET Framework 4.8
# targeting pack/SDK). WiX 3.14.1 and NuGet are already staged portably under tools\.

$ErrorActionPreference = 'Stop'
$log = Join-Path $PSScriptRoot 'vs-install.log'
"START $(Get-Date -Format o)" | Out-File -LiteralPath $log -Append -Encoding utf8

if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Error 'This script must run elevated (Run as administrator).'
    exit 740
}

$bootstrapper = Join-Path $PSScriptRoot 'vs_BuildTools.exe'
if (-not (Test-Path -LiteralPath $bootstrapper)) {
    throw "Bootstrapper missing: $bootstrapper"
}

$vsArgs = @(
    '--quiet', '--wait', '--norestart', '--nocache',
    '--add', 'Microsoft.VisualStudio.Workload.ManagedDesktop',
    '--add', 'Microsoft.Net.Component.4.8.TargetingPack',
    '--add', 'Microsoft.Net.Component.4.8.SDK',
    '--add', 'Microsoft.VisualStudio.Component.NuGet',
    '--includeRecommended'
)

Write-Host 'Installing Visual Studio 2022 Build Tools (this takes several minutes)...'
$proc = Start-Process -FilePath $bootstrapper -ArgumentList $vsArgs -Wait -PassThru
"EXIT $($proc.ExitCode) $(Get-Date -Format o)" | Out-File -LiteralPath $log -Append -Encoding utf8

Write-Host "Bootstrapper exit code: $($proc.ExitCode)"
exit $proc.ExitCode
