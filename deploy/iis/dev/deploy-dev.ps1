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
  Datenbank: je Stand eine eigene Datenbank <DatenbankPraefix>_<stand> auf -SqlServer (Windows-Anmeldung des
  App-Pools). Die Anwendung legt sie beim ersten Start an und migriert sie; dafür erhält das Konto des App-Pools
  die Serverrolle dbcreator (mit sqlcmd, sonst Hinweis mit dem nötigen SQL). Start-Mandant «dev» («Entwicklung»).
  Ein PR ohne eigene Datenbank erhält beim ersten Deploy eine Kopie der testbase-Datenbank (Sicherung und
  Wiederherstellung auf demselben Server), bestehende PR-Datenbanken bleiben unberührt.
  Lokale Einstellungen (nie einchecken) stehen in deploy\iis\dev\dev.local.json, Vorlage dev.example.json:
  SqlServer, DatenbankPraefix, Umgebung, Ports, StartMandanten, PrDatenbankAusTestbase und beliebige
  weitere Umgebungsvariablen der Anwendung. Werte auf der Befehlszeile gehen der Datei vor.
  Benötigt Administratorrechte (IIS-Konfiguration) und einmalig deploy\iis\dev\einrichten.ps1.

.EXAMPLE
  powershell -File deploy\iis\dev\deploy-dev.ps1 -Testbase        # origin/main
  powershell -File deploy\iis\dev\deploy-dev.ps1 -Pr 12           # PR 12
  powershell -File deploy\iis\dev\deploy-dev.ps1 -Pr 11,13        # PR 11 und PR 13
  powershell -File deploy\iis\dev\deploy-dev.ps1 -All             # testbase und alle offenen PRs
  powershell -File deploy\iis\dev\deploy-dev.ps1 -Pr 12 -Entfernen   # Site, App-Pool, Ordner und Datenbank von PR 12 löschen
  powershell -File deploy\iis\dev\deploy-dev.ps1 -Pr 12 -SqlServer 'localhost\SQLEXPRESS'
  powershell -File deploy\iis\dev\deploy-dev.ps1 -All -PaketwarnungenErlauben   # NU1903 u. ä. nur als Warnung
#>
[CmdletBinding()]
param(
  # Text statt [int[]]: Über powershell -File käme «-Pr 11,13» sonst als 1113 an (Komma als Tausendertrennzeichen)
  [string[]] $Pr,
  [switch] $All,
  [switch] $Testbase,
  [switch] $Entfernen,
  [string] $Root = 'C:\inetpub\swiftwaterdotnet',
  [int] $BasisPort = 8090,
  [int] $PrBasisPort = 9000,
  [string] $Umgebung = 'Dev',
  [string] $SqlServer = 'localhost',
  [string] $DatenbankPraefix = 'SwiftwaterDev',
  [string] $Einstellungen,
  [switch] $OhneWeb,
  # Bekannte Sicherheitslücken in Paketen (NU1901 bis NU1904) nur als Warnung: Stände ausliefern, die erst
  # nach einer neuen Meldung nicht mehr bauen, bis der PR die Korrektur von main übernommen hat. Nur für DEV.
  [switch] $PaketwarnungenErlauben
)

$ErrorActionPreference = 'Stop'
# PR-Nummern: «11,13», «11 13» oder mehrere Werte
$Pr = @($Pr | ForEach-Object { "$_" -split '[,;\s]+' } | Where-Object { $_ } | ForEach-Object {
    if ($_ -notmatch '^\d+$') { throw "Ungültige PR-Nummer: $_" }
    [int]$_
  })
function Check($was) { if ($LASTEXITCODE -ne 0) { throw "$was fehlgeschlagen (Exit-Code $LASTEXITCODE)" } }

# Lokale Einstellungen: Werte aus der Datei, ausser sie wurden auf der Befehlszeile angegeben
# (Standardpfad hier statt im param-Block: Dort ist $PSScriptRoot unter Windows PowerShell 5.1 leer)
if (-not $Einstellungen) { $Einstellungen = Join-Path $PSScriptRoot 'dev.local.json' }
$startMandanten = @(@{ Kennung = 'dev'; Name = 'Entwicklung' })
$prDatenbankAusTestbase = $true
$weitereVariablen = [ordered]@{}
if (Test-Path $Einstellungen) {
  Write-Host "Lokale Einstellungen aus $Einstellungen"
  $lokal = Get-Content $Einstellungen -Raw -Encoding UTF8 | ConvertFrom-Json
  foreach ($p in 'Root', 'BasisPort', 'PrBasisPort', 'Umgebung', 'SqlServer', 'DatenbankPraefix') {
    if ($null -ne $lokal.$p -and -not $PSBoundParameters.ContainsKey($p)) { Set-Variable -Name $p -Value $lokal.$p }
  }
  if ($null -ne $lokal.StartMandanten) { $startMandanten = @($lokal.StartMandanten) }
  if ($null -ne $lokal.PrDatenbankAusTestbase) { $prDatenbankAusTestbase = [bool]$lokal.PrDatenbankAusTestbase }
  if ($null -ne $lokal.Umgebungsvariablen) {
    foreach ($e in $lokal.Umgebungsvariablen.PSObject.Properties) { $weitereVariablen[$e.Name] = [string]$e.Value }
  }
}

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

# Port für eine neue Site: weder von einer anderen Site noch von einem Programm ausserhalb von IIS belegt
# (z. B. Hersteller-Dienste auf 127.0.0.1). Nur vor dem Anlegen prüfen: Danach lauscht die eigene Site dort.
function Assert-PortFrei($port) {
  $belegt = Get-WebBinding | Where-Object { $_.bindingInformation -match ":$port`:" }
  if ($belegt) { throw "Port $port ist schon von einer anderen Site belegt." }
  $lauscher = Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue | Select-Object -First 1
  if ($lauscher) {
    $programm = (Get-Process -Id $lauscher.OwningProcess -ErrorAction SilentlyContinue).ProcessName
    throw "Port $port ist von einem anderen Programm belegt ($programm, Prozess $($lauscher.OwningProcess)). Anderen Port mit -PrBasisPort bzw. -BasisPort wählen."
  }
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
    Assert-PortFrei $port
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

function Get-Datenbank($name) { "${DatenbankPraefix}_$name" }

# Setzt eine Umgebungsvariable der Anwendung in der web.config (aspNetCore/environmentVariables)
function Set-WebConfigVariable([xml] $xml, [string] $name, [string] $wert) {
  $liste = $xml.SelectSingleNode('//aspNetCore/environmentVariables')
  $var = $liste.SelectSingleNode("environmentVariable[@name='$name']")
  if (-not $var) {
    $var = $xml.CreateElement('environmentVariable')
    $var.SetAttribute('name', $name)
    [void]$liste.AppendChild($var)
  }
  $var.SetAttribute('value', $wert)
}

# Führt SQL auf -SqlServer aus (Windows-Anmeldung). Ohne sqlcmd: Hinweis mit dem SQL, kein Abbruch.
# -C: dem Zertifikat des lokalen Servers vertrauen (sqlcmd ab ODBC 18 verschlüsselt immer, lokal meist selbstsigniert).
# Gibt $true zurück, wenn das SQL ausgeführt wurde.
function Invoke-Sql([string] $sql, [string] $zweck) {
  if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    Write-Warning "   sqlcmd fehlt. $zweck bitte von Hand auf $SqlServer ausführen:`n$sql"
    return $false
  }
  $ErrorActionPreference = 'Continue'
  $ausgabe = & sqlcmd -S $SqlServer -E -C -b -Q $sql 2>&1
  $ok = $LASTEXITCODE -eq 0
  if (-not $ok) { Write-Warning "   $zweck fehlgeschlagen (sqlcmd Exit-Code $LASTEXITCODE): $($ausgabe -join ' ')`nSQL:`n$sql" }
  $global:LASTEXITCODE = 0
  return $ok
}

# Fragt einen einzelnen Wert ab (leer bei Fehler oder ohne sqlcmd)
function Get-SqlWert([string] $sql) {
  if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { return '' }
  $ErrorActionPreference = 'Continue'
  $wert = & sqlcmd -S $SqlServer -E -C -b -h -1 -W -Q "SET NOCOUNT ON; $sql" 2>$null
  $global:LASTEXITCODE = 0
  return "$wert".Trim()
}

# Neuer PR ohne Datenbank: Kopie der testbase-Datenbank (Sicherung COPY_ONLY und Wiederherstellung unter neuem
# Namen), Besitzer wird das Konto des App-Pools. Ohne testbase-Datenbank legt die Anwendung eine leere an.
function Copy-TestbaseDatenbank($name, $pool) {
  $ziel = Get-Datenbank $name
  $quelle = Get-Datenbank 'testbase'
  if ((Get-SqlWert "SELECT CASE WHEN DB_ID(N'$ziel') IS NULL THEN 0 ELSE 1 END") -ne '0') { return }
  if ((Get-SqlWert "SELECT CASE WHEN DB_ID(N'$quelle') IS NULL THEN 0 ELSE 1 END") -ne '1') {
    Write-Host "   keine Datenbank ${quelle}: $ziel entsteht leer beim ersten Start"
    return
  }
  Write-Host "   Datenbank $ziel als Kopie von $quelle anlegen"
  $login = "IIS AppPool\$pool"
  $sql = @"
DECLARE @bak nvarchar(4000) = CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(4000)) + N'\$quelle-kopie.bak';
DECLARE @daten nvarchar(4000) = CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(4000)) + N'$ziel.mdf';
DECLARE @log nvarchar(4000) = CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(4000)) + N'${ziel}_log.ldf';
DECLARE @d sysname = (SELECT name FROM [$quelle].sys.database_files WHERE type = 0);
DECLARE @l sysname = (SELECT name FROM [$quelle].sys.database_files WHERE type = 1);
BACKUP DATABASE [$quelle] TO DISK = @bak WITH COPY_ONLY, INIT, FORMAT;
RESTORE DATABASE [$ziel] FROM DISK = @bak WITH MOVE @d TO @daten, MOVE @l TO @log, RECOVERY;
ALTER AUTHORIZATION ON DATABASE::[$ziel] TO [$login];
"@
  [void](Invoke-Sql $sql "Kopie der Datenbank $quelle nach $ziel")
}

# Das Konto des App-Pools darf seine Datenbank anlegen (dbcreator) und wird damit deren Besitzer.
function Grant-Datenbank($pool) {
  $login = "IIS AppPool\$pool"
  $sql = "IF SUSER_ID(N'$login') IS NULL CREATE LOGIN [$login] FROM WINDOWS; ALTER SERVER ROLE dbcreator ADD MEMBER [$login];"
  [void](Invoke-Sql $sql "Anmeldung für $login")
}

# Hält den App-Pool an und wartet, bis seine Worker-Prozesse beendet sind: Erst dann sind die DLLs im Ordner frei.
function Stop-Pool($pool) {
  $prozesse = @(Get-CimInstance Win32_Process -Filter "Name = 'w3wp.exe'" |
      Where-Object { $_.CommandLine -match "-ap `"$([regex]::Escape($pool))`"" } |
      ForEach-Object { $_.ProcessId })
  if ((Get-WebAppPoolState -Name $pool).Value -ne 'Stopped') { Stop-WebAppPool -Name $pool }
  foreach ($id in $prozesse) {
    $p = Get-Process -Id $id -ErrorAction SilentlyContinue
    if ($p -and -not $p.WaitForExit(30000)) {
      Write-Warning "   Worker-Prozess $id von $pool endet nicht, wird beendet"
      Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
    }
  }
}

# Löscht einen Ordner; wiederholt kurz, solange Dateien noch gesperrt sind. Gibt $true zurück, wenn er weg ist.
function Remove-Ordner($ordner) {
  for ($versuch = 1; $versuch -le 5; $versuch++) {
    try {
      Remove-Item $ordner -Recurse -Force -ErrorAction Stop
      return $true
    } catch {
      if ($versuch -eq 5) { Write-Warning "   Ordner $ordner nicht gelöscht: $($_.Exception.Message)"; return $false }
      Start-Sleep -Seconds 2
    }
  }
}

# Entfernt Site, App-Pool, Ordner, Datenbank und SQL-Anmeldung eines Stands. Schlägt ein Schritt fehl,
# laufen die übrigen trotzdem; am Ende eine Warnung mit dem, was liegen blieb.
function Remove-Stand($name) {
  Write-Host "=== $name entfernen"
  $pool = "SwiftwaterNET-$name"
  $offen = @()
  if (Test-Path "IIS:\AppPools\$pool") { Stop-Pool $pool }
  if (Test-Path "IIS:\Sites\$pool") { Remove-Website -Name $pool }
  if (Test-Path "IIS:\AppPools\$pool") { Remove-WebAppPool -Name $pool }
  $ordner = Join-Path $Root $name
  if ((Test-Path $ordner) -and -not (Remove-Ordner $ordner)) { $offen += "Ordner $ordner" }
  # Erst die Datenbank (ihr Besitzer ist die Anmeldung des App-Pools), dann die Anmeldung
  $db = Get-Datenbank $name
  if (-not (Invoke-Sql "IF DB_ID(N'$db') IS NOT NULL BEGIN ALTER DATABASE [$db] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$db]; END" "Löschen der Datenbank $db")) {
    $offen += "Datenbank $db"
  }
  $login = "IIS AppPool\$pool"
  if (-not (Invoke-Sql "IF SUSER_ID(N'$login') IS NOT NULL DROP LOGIN [$login];" "Löschen der Anmeldung $login")) {
    $offen += "Anmeldung $login"
  }
  if ($offen) { Write-Warning "$name nur teilweise entfernt, übrig: $($offen -join ', ')" } else { Write-Host "   $name entfernt" }
}

# Fragt /api/health/bereit (mit Datenbank) ab. Gibt bei Erfolg nichts zurück, sonst die Fehlermeldung.
function Test-Bereit($port) {
  try {
    $antwort = Invoke-WebRequest "http://localhost:$port/api/health/bereit" -UseBasicParsing -TimeoutSec 120
    Write-Host "   /api/health/bereit (mit Datenbank): $($antwort.Content)"
    return $null
  } catch {
    return $_.Exception.Message
  }
}

function Deploy-Stand($name, $ref, $port) {
  Write-Host "=== $name ($ref) -> http://localhost:$port"
  # Vor dem Bauen, damit ein belegter Port nicht erst nach Minuten auffällt
  if (-not (Test-Path "IIS:\Sites\SwiftwaterNET-$name")) { Assert-PortFrei $port }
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

    # web.config: Umgebung, Datenbank und Start-Mandant des DEV-Systems
    $wc = Join-Path $paket 'web.config'
    [xml]$xml = Get-Content $wc -Raw -Encoding UTF8
    Set-WebConfigVariable $xml 'ASPNETCORE_ENVIRONMENT' $Umgebung
    Set-WebConfigVariable $xml 'ConnectionStrings__System' "Server=$SqlServer;Database=$(Get-Datenbank $name);Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True"
    for ($i = 0; $i -lt $startMandanten.Count; $i++) {
      Set-WebConfigVariable $xml "Plattform__StartMandanten__${i}__Kennung" $startMandanten[$i].Kennung
      Set-WebConfigVariable $xml "Plattform__StartMandanten__${i}__Name" $startMandanten[$i].Name
    }
    foreach ($e in $weitereVariablen.GetEnumerator()) { Set-WebConfigVariable $xml $e.Key $e.Value }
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
    Grant-Datenbank $pool
    if ($name -ne 'testbase' -and $prDatenbankAusTestbase) { Copy-TestbaseDatenbank $name $pool }
    Remove-Item $offline -Force
    Start-WebAppPool -Name $pool -ErrorAction SilentlyContinue
    if ((Get-WebsiteState -Name $pool).Value -ne 'Started') { Start-Website -Name $pool }

    # Entsteht die Datenbank leer, scheitert der erste Start gelegentlich mit «Database ... already exists»
    # (zwei Starts kurz nacheinander legen sie gleichzeitig an). Die Datenbank ist dann da: einmal neu starten.
    $fehler = Test-Bereit $port
    if ($fehler) {
      Write-Host "   Fehlstart ($fehler), App-Pool $pool wird neu gestartet"
      Restart-WebAppPool -Name $pool
      Start-Sleep -Seconds 2
      $fehler = Test-Bereit $port
    }
    if ($fehler) {
      Write-Warning "   /api/health/bereit antwortet nicht: $fehler. Ursache im Ereignisprotokoll (Anwendung, «IIS AspNetCore Module V2») oder mit stdoutLogEnabled in $ordner\web.config."
    }
  } finally {
    git -C $repo worktree remove --force $tmp 2>$null
    $global:LASTEXITCODE = 0
  }
}

git -C $repo fetch origin --prune --quiet; Check 'git fetch'

if ($PaketwarnungenErlauben) {
  # MSBuild übernimmt Umgebungsvariablen als Eigenschaften; paket.ps1 erbt sie.
  Write-Warning 'Bekannte Sicherheitslücken in Paketen (NU1901 bis NU1904) gelten nur als Warnung.'
  $env:WarningsNotAsErrors = 'NU1901;NU1902;NU1903;NU1904'
}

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

# Scheitert ein Stand (z. B. der Build), folgen die übrigen trotzdem; am Ende eine Übersicht.
$gescheitert = @()
$staende = @()
if ($Testbase) { $staende += , @('testbase', 'origin/main', $BasisPort, $null) }
foreach ($n in $Pr) { $staende += , @("pr$n", "origin/pr/$n", ($PrBasisPort + $n), $n) }
foreach ($s in $staende) {
  try {
    if ($null -ne $s[3]) { git -C $repo fetch origin "+refs/pull/$($s[3])/head:refs/remotes/origin/pr/$($s[3])" --quiet; Check "fetch PR $($s[3])" }
    Deploy-Stand $s[0] $s[1] $s[2]
  } catch {
    Write-Warning "$($s[0]) nicht ausgeliefert: $($_.Exception.Message)"
    $gescheitert += $s[0]
    $global:LASTEXITCODE = 0
  }
}
if ($gescheitert) {
  Write-Warning "Nicht ausgeliefert: $($gescheitert -join ', ') (von $($staende.Count))"
  exit 1
}
