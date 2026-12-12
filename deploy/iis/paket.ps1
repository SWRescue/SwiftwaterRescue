<#
.SYNOPSIS
  Erstellt das Paket für On-Premise auf Windows/IIS (ADR 0008): API und Angular-Oberfläche in einem Ordner.

.EXAMPLE
  ./deploy/iis/paket.ps1                       # Ergebnis in artifacts/iis und artifacts/swiftwater-iis.zip
  ./deploy/iis/paket.ps1 -System dev           # lokales DEV mit grün umrandeten Symbolen
  ./deploy/iis/paket.ps1 -Version 0.2.0 -Ausgabe C:\temp\swr
#>
[CmdletBinding()]
param(
  [string] $Version = (Get-Content (Join-Path $PSScriptRoot '../../VERSION') -Raw).Trim(),
  [string] $Ausgabe = (Join-Path $PSScriptRoot '../../artifacts/iis'),
  [switch] $OhneWeb,
  # App-Symbole und Name der installierten App (RB-11): prod ohne Rand, test orange, dev grün
  [ValidateSet('prod', 'test', 'dev')] [string] $System = 'prod'
)

$ErrorActionPreference = 'Stop'
$wurzel = Resolve-Path (Join-Path $PSScriptRoot '../..')

if (Test-Path $Ausgabe) { Remove-Item $Ausgabe -Recurse -Force }

Write-Host '1/3 API veröffentlichen'
dotnet publish (Join-Path $wurzel 'src/Swiftwater.Api') -c Release -o $Ausgabe "-p:Version=$Version"
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish fehlgeschlagen' }

if (-not $OhneWeb) {
  Write-Host '2/3 Angular bauen'
  Push-Location (Join-Path $wurzel 'web')
  try {
    npm ci
    if ($LASTEXITCODE -ne 0) { throw 'npm ci fehlgeschlagen' }
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'ng build fehlgeschlagen' }
  } finally { Pop-Location }

  $wwwroot = Join-Path $Ausgabe 'wwwroot'
  New-Item -ItemType Directory -Force $wwwroot | Out-Null
  Copy-Item (Join-Path $wurzel 'web/dist/swiftwater-web/browser/*') $wwwroot -Recurse -Force
  # Nur für Azure Static Web Apps; unter IIS ohne Bedeutung
  Remove-Item (Join-Path $wwwroot 'staticwebapp.config.json') -ErrorAction SilentlyContinue
  Set-Content (Join-Path $wwwroot 'config.json') "{ `"apiBasis`": `"`", `"system`": `"$System`" }" -Encoding utf8
}

Write-Host '3/3 IIS-Einstellungen und Zip'
Copy-Item (Join-Path $PSScriptRoot 'web.config') $Ausgabe -Force
Copy-Item (Join-Path $PSScriptRoot 'appsettings.Production.example.json') $Ausgabe -Force
Copy-Item (Join-Path $PSScriptRoot 'INSTALLATION.md') $Ausgabe -Force

$zip = Join-Path (Split-Path $Ausgabe -Parent) 'swiftwater-iis.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $Ausgabe '*') -DestinationPath $zip
Write-Host "Fertig: $zip"
