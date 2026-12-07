<#
.SYNOPSIS
  Richtet den lokalen IIS einmalig für das DEV-Environment des Neubaus ein (als Administrator ausführen).

.DESCRIPTION
  Prüft das .NET 10 Hosting Bundle (AspNetCoreModuleV2), aktiviert die Windows-Features
  WebSocket-Protokoll und Anwendungsinitialisierung (deploy/iis/INSTALLATION.md) und legt den
  Wurzelordner an. Sites und App-Pools legt deploy-dev.ps1 beim ersten Deploy je Stand an.
  Mehrfach ausführbar: Bereits Vorhandenes bleibt unverändert.

.EXAMPLE
  powershell -File deploy\iis\dev\einrichten.ps1
#>
[CmdletBinding()]
param(
  [string] $Root = 'C:\inetpub\swiftwaterdotnet'
)

$ErrorActionPreference = 'Stop'

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { throw 'Bitte als Administrator ausführen.' }

Write-Host '1/3 Windows-Features (IIS, WebSocket, Anwendungsinitialisierung)'
$features = 'IIS-WebServerRole', 'IIS-WebServer', 'IIS-WebSockets', 'IIS-ApplicationInit', 'IIS-ManagementConsole', 'IIS-ManagementScriptingTools'
foreach ($f in $features) {
  $zustand = (Get-WindowsOptionalFeature -Online -FeatureName $f).State
  if ($zustand -ne 'Enabled') {
    Write-Host "   aktiviere $f"
    Enable-WindowsOptionalFeature -Online -FeatureName $f -All -NoRestart | Out-Null
  } else {
    Write-Host "   $f ist aktiv"
  }
}

Write-Host '2/3 .NET 10 Hosting Bundle'
$ancm = Join-Path $env:ProgramFiles 'IIS\Asp.Net Core Module\V2\aspnetcorev2.dll'
$runtime = (& dotnet --list-runtimes) -match '^Microsoft\.AspNetCore\.App 10\.'
if ((Test-Path $ancm) -and $runtime) {
  Write-Host '   vorhanden'
} else {
  Write-Warning @'
Das .NET 10 Hosting Bundle fehlt (AspNetCoreModuleV2 nicht gefunden). Installieren mit
   winget install --id Microsoft.DotNet.HostingBundle.10 -e
oder von https://dotnet.microsoft.com/download/dotnet/10.0 («Hosting Bundle»), danach
   iisreset
und dieses Skript erneut ausführen.
'@
  exit 1
}

Write-Host "3/3 Wurzelordner $Root"
New-Item -ItemType Directory -Force $Root | Out-Null

Write-Host 'Fertig. Ausliefern mit: powershell -File deploy\iis\dev\deploy-dev.ps1 -Testbase'
