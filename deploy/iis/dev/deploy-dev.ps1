<#
.SYNOPSIS
  Liefert Stände des Neubaus ins lokale DEV-Environment (IIS) aus: je Stand eine eigene Site mit eigenem Port.

.DESCRIPTION
  Ausgeliefert wird der gepushte Stand (origin/main bzw. der Head eines PR), nicht die Arbeitskopie:
  Der Stand wird in einen temporären Git-Worktree ausgecheckt und mit dessen deploy/iis/paket.ps1 gebaut.
  Je Stand gibt es einen Ordner unter -Root, einen App-Pool (Kein verwalteter Code, AlwaysRunning) und
  eine Site:
    testbase (origin/main)  http://localhost:<BasisPort>          (Standard 8090)
    PR <n>                  http://localhost:<PrBasisPort + n>    (Standard 9000 + n)
  Beim Aktualisieren liegt app_offline.htm im Ordner; appsettings.Production.json und logs\ bleiben erhalten.
  In der web.config wird ASPNETCORE_ENVIRONMENT auf -Umgebung gesetzt (Standard «Dev», sichtbar auf der Startseite).
  Benötigt Administratorrechte (IIS-Konfiguration) und einmalig deploy\iis\dev\einrichten.ps1.

.EXAMPLE
  powershell -File deploy\iis\dev\deploy-dev.ps1 -Testbase        # origin/main
  powershell -File deploy\iis\dev\deploy-dev.ps1 -Pr 12           # PR 12
  powershell -File deploy\iis\dev\deploy-dev.ps1 -All             # testbase und alle offenen PRs
  powershell -File deploy\iis\dev\deploy-dev.ps1 -Pr 12 -Entfernen   # Site, App-Pool und Ordner von PR 12 löschen
#>
[CmdletBinding()]
param(
  [int[]] $Pr,
  [switch] $All,
  [switch] $Testbase,
  [switch] $Entfernen,
  [string] $Root = 'C:\inetpub\swiftwaterdotnet',
  [int] $BasisPort = 8090,
  [int] $PrBasisPort = 9000,
  [string] $Umgebung = 'Dev',
  [switch] $OhneWeb
)

$ErrorActionPreference = 'Stop'
function Check($was) { if ($LASTEXITCODE -ne 0) { throw "$was fehlgeschlagen (Exit-Code $LASTEXITCODE)" } }

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { throw 'Bitte als Administrator ausführen (IIS-Konfiguration).' }
if (-not (Test-Path (Join-Path $env:ProgramFiles 'IIS\Asp.Net Core Module\V2\aspnetcorev2.dll'))) {
  throw '.NET 10 Hosting Bundle fehlt. Zuerst deploy\iis\dev\einrichten.ps1 ausführen.'
}
Import-Module WebAdministration

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$appcmd = Join-Path $env:windir 'System32\inetsrv\appcmd.exe'
# paket.ps1 ist UTF-8 ohne BOM: mit PowerShell 7 ausführen, wenn vorhanden
$ps = if (Get-Command pwsh -ErrorAction SilentlyContinue) { 'pwsh' } else { 'powershell' }

# Version wie im CI: letzter Tag vX.Y.Z, sonst 0.1.0
function Get-SwVersion($ref) {
  $ErrorActionPreference = 'Continue'
  $d = git -C $repo describe --tags --match 'v[0-9]*' --abbrev=0 $ref 2>$null
  $global:LASTEXITCODE = 0
  if ("$d" -match '^v(\d+\.\d+\.\d+)$') { return $Matches[1] }
  return '0.1.0'
}

function Install-Site($name, $port, $ordner) {
  $pool = "SwiftwaterNET-$name"
  if (-not (Test-Path "IIS:\AppPools\$pool")) {
    Write-Host "   App-Pool $pool anlegen"
    New-WebAppPool -Name $pool | Out-Null
  }
  Set-ItemProperty "IIS:\AppPools\$pool" -Name managedRuntimeVersion -Value ''
  Set-ItemProperty "IIS:\AppPools\$pool" -Name startMode -Value 'AlwaysRunning'
  Set-ItemProperty "IIS:\AppPools\$pool" -Name processModel.idleTimeout -Value ([TimeSpan]::Zero)

  if (-not (Test-Path "IIS:\Sites\$pool")) {
    $belegt = Get-WebBinding | Where-Object { $_.bindingInformation -match ":$port`:" }
    if ($belegt) { throw "Port $port ist schon von einer anderen Site belegt." }
    Write-Host "   Site $pool auf Port $port anlegen"
    New-Website -Name $pool -Port $port -PhysicalPath $ordner -ApplicationPool $pool | Out-Null
  }
  Set-ItemProperty "IIS:\Sites\$pool" -Name applicationDefaults.preloadEnabled -Value $true
  # Die web.config des Pakets setzt Abschnitte, die IIS auf Serverebene sperren kann (sonst 500.19, 0x80070021).
  # Nur für diese Site entsperren, nicht für den ganzen Server.
  foreach ($abschnitt in 'system.webServer/handlers', 'system.webServer/webSocket', 'system.webServer/security/requestFiltering') {
    & $appcmd unlock config $pool "-section:$abschnitt" -commit:apphost | Out-Null
    Check "Entsperren von $abschnitt"
  }

  & icacls $ordner /grant "IIS AppPool\${pool}:(OI)(CI)RX" /T /Q | Out-Null
  Check 'icacls'
  # logs\ für stdoutLogEnabled (bei Startfehlern in der web.config einschalten)
  $logs = Join-Path $ordner 'logs'
  New-Item -ItemType Directory -Force $logs | Out-Null
  & icacls $logs /grant "IIS AppPool\${pool}:(OI)(CI)M" /Q | Out-Null
  return $pool
}

function Remove-Stand($name) {
  $pool = "SwiftwaterNET-$name"
  if (Test-Path "IIS:\Sites\$pool") { Remove-Website -Name $pool }
  if (Test-Path "IIS:\AppPools\$pool") { Remove-WebAppPool -Name $pool }
  $ordner = Join-Path $Root $name
  if (Test-Path $ordner) { Remove-Item $ordner -Recurse -Force }
  Write-Host "$name entfernt"
}

function Deploy-Stand($name, $ref, $port) {
  Write-Host "=== $name ($ref) -> http://localhost:$port"
  $sha = (git -C $repo rev-parse --short $ref).Trim(); Check "rev-parse $ref"
  $version = Get-SwVersion $ref
  $tmp = Join-Path $env:TEMP "swr-dev-$name"
  $paket = Join-Path $tmp 'artifacts\iis'

  if (Test-Path $tmp) { git -C $repo worktree remove --force $tmp 2>$null; Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue }
  git -C $repo worktree add --detach $tmp $ref | Out-Null; Check 'git worktree add'
  try {
    $argumente = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $tmp 'deploy\iis\paket.ps1'), '-Version', $version, '-Ausgabe', $paket)
    if ($OhneWeb) { $argumente += '-OhneWeb' }
    & $ps @argumente; Check 'paket.ps1'

    # web.config: Umgebung des DEV-Systems
    $wc = Join-Path $paket 'web.config'
    [xml]$xml = Get-Content $wc -Raw -Encoding UTF8
    $var = $xml.SelectSingleNode("//aspNetCore/environmentVariables/environmentVariable[@name='ASPNETCORE_ENVIRONMENT']")
    $var.SetAttribute('value', $Umgebung)
    $xml.Save($wc)
    Set-Content (Join-Path $paket 'deployed.txt') "$ref $sha $version $(Get-Date -Format s)" -Encoding UTF8

    $ordner = Join-Path $Root $name
    New-Item -ItemType Directory -Force $ordner | Out-Null
    $offline = Join-Path $ordner 'app_offline.htm'
    Set-Content $offline '<!doctype html><title>Swiftwater DEV</title><p>Wird aktualisiert ...</p>' -Encoding UTF8
    Start-Sleep -Seconds 2   # ANCM beendet die Anwendung, Dateien werden frei
    & robocopy $paket $ordner /MIR /NFL /NDL /NJH /NJS /NP /XF app_offline.htm appsettings.Production.json /XD logs | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy fehlgeschlagen (Exit-Code $LASTEXITCODE)" }
    $global:LASTEXITCODE = 0

    $pool = Install-Site $name $port $ordner
    Remove-Item $offline -Force
    Start-WebAppPool -Name $pool -ErrorAction SilentlyContinue
    if ((Get-WebsiteState -Name $pool).Value -ne 'Started') { Start-Website -Name $pool }

    try {
      $antwort = Invoke-WebRequest "http://localhost:$port/api/health" -UseBasicParsing -TimeoutSec 60
      Write-Host "   /api/health: $($antwort.Content)"
    } catch {
      Write-Warning "   /api/health antwortet nicht: $($_.Exception.Message). Für Details stdoutLogEnabled in $ordner\web.config einschalten."
    }
  } finally {
    git -C $repo worktree remove --force $tmp 2>$null
    $global:LASTEXITCODE = 0
  }
}

git -C $repo fetch origin --prune --quiet; Check 'git fetch'

if ($All) {
  $Testbase = $true
  $Pr = @(gh pr list --repo SWRescue/SwiftwaterRescue --state open --json number --jq '.[].number' | ForEach-Object { [int]$_ })
  Check 'gh pr list'
}
if (-not $Testbase -and -not $Pr) { throw 'Angeben: -Testbase, -Pr <Nummer> oder -All' }

if ($Entfernen) {
  if ($Testbase) { Remove-Stand 'testbase' }
  foreach ($n in $Pr) { Remove-Stand "pr$n" }
  return
}

if ($Testbase) { Deploy-Stand 'testbase' 'origin/main' $BasisPort }
foreach ($n in $Pr) {
  git -C $repo fetch origin "+refs/pull/$n/head:refs/remotes/origin/pr/$n" --quiet; Check "fetch PR $n"
  Deploy-Stand "pr$n" "origin/pr/$n" ($PrBasisPort + $n)
}
