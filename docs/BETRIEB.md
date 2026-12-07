# Betrieb

## Testsystem auf Azure

Ressourcen und Kosten nach [ADR 0013](adr/0013-kostenrahmen-testsystem.md), beschrieben in `deploy/azure/main.bicep`:

| Ressource | Stufe 1 | Stufe 2 |
|---|---|---|
| App Service Plan (Linux) | F1 | B1 |
| App Service `swr-test-api-…` (.NET 10) | ✔ | ✔, «Always On» |
| Azure SQL `swiftwater` | Gratisangebot Serverless, pausiert bei Erschöpfung | Basic 5 DTU |
| Static Web App `swr-test-web` (Westeuropa) | Free | Free |
| Storage Account (Blob, Container `dateien`) | Standard LRS | Standard LRS |
| Log Analytics und Application Insights | Tageslimit 1 GB | Tageslimit 1 GB |
| Budget-Warnung | 10 CHF | 30 CHF |

Sicherheit: Die Datenbank kennt nur Anmeldungen über Entra ID (keine SQL-Passwörter); die API meldet sich mit ihrer verwalteten Identität an. Der Storage Account erlaubt keinen Zugriff mit Schlüsseln; die API hat die Rolle «Storage Blob Data Contributor».

### Azure einrichten (einmalig, durch den Auftraggeber)
1. **Ressourcengruppe** in Switzerland North anlegen, z. B. `swr-test`.
2. **Entra-ID-Gruppe** für die Administration der Datenbank anlegen (z. B. `swr-sql-admins`), sich selbst aufnehmen. Anzeigename und Objekt-ID notieren.
3. **App-Registrierung** für GitHub Actions anlegen (`swr-github`), dann unter «Zertifikate & Geheimnisse» → «Verbundanmeldeinformationen» → «GitHub Actions»:
   - Organisation `SWRescue`, Repository `SwiftwaterRescue`, Entität «Branch», Name `main`.
4. Der App-Registrierung auf der Ressourcengruppe die Rollen **Mitwirkender** und **Administrator für Benutzerzugriff** geben (die zweite braucht Bicep für die Rollenzuweisung Blob Storage). Für die Budget-Warnung zusätzlich **Mitwirkender für Kostenverwaltung**.
5. Im GitHub-Repository unter «Settings» → «Secrets and variables» → «Actions» → **Variables** eintragen:

| Variable | Wert |
|---|---|
| `AZURE_CLIENT_ID` | Anwendungs-ID der App-Registrierung |
| `AZURE_TENANT_ID` | Verzeichnis-ID |
| `AZURE_SUBSCRIPTION_ID` | Abonnement-ID |
| `AZURE_RESOURCE_GROUP` | `swr-test` |
| `SWR_SQL_ADMIN_NAME` | Anzeigename der Gruppe aus Schritt 2 |
| `SWR_SQL_ADMIN_OBJEKT_ID` | Objekt-ID der Gruppe |
| `SWR_KOSTENSTUFE` | `1` (später `2`) |
| `SWR_BUDGET_EMAIL` | E-Mail-Adresse für die Budget-Warnung |

   Es sind **Variablen**, keine Geheimnisse: Dank OIDC gibt es kein Passwort. Bewusst keine GitHub-«Environments», weil diese in privaten Repositories ohne bezahlten GitHub-Plan nicht verfügbar sind.

6. Workflow **«Azure Testsystem»** von Hand starten (Actions → Run workflow). Ohne `AZURE_CLIENT_ID` wird er übersprungen.
7. Nach dem ersten Lauf des Workflows in der Datenbank als Mitglied der Admin-Gruppe ausführen, damit die API zugreifen darf. **Nötig, bevor die API startet**: Sie wendet beim Start die Migrationen an und startet ohne diese Rechte nicht (der Rauchtest des Workflows schlägt dann fehl; nach dem SQL den Workflow erneut starten):
   ```sql
   CREATE USER [swr-test-api-<kennung>] FROM EXTERNAL PROVIDER;
   ALTER ROLE db_datareader ADD MEMBER [swr-test-api-<kennung>];
   ALTER ROLE db_datawriter ADD MEMBER [swr-test-api-<kennung>];
   ALTER ROLE db_ddladmin  ADD MEMBER [swr-test-api-<kennung>];
   ```
8. Im Azure-Portal bei der Datenbank prüfen, dass beim Gratisangebot «Datenbank bis Monatsende pausieren» gewählt ist (Bicep setzt es, ADR 0013 verlangt es ausdrücklich).

### Wechsel auf Stufe 2
Variable `SWR_KOSTENSTUFE` auf `2` setzen und den Workflow mit «Nur Bicep» starten. Der Wechsel der Datenbank von Serverless auf Basic dauert einige Minuten.

## On-Premise auf Windows/IIS
Paket aus dem CI (Artefakt «iis-paket») oder lokal mit `deploy/iis/paket.ps1`; Installation in [deploy/iis/INSTALLATION.md](../deploy/iis/INSTALLATION.md).

### Lokales DEV-Environment (IIS)
Für Tests auf dem eigenen Rechner liefert `deploy/iis/dev/deploy-dev.ps1` gepushte Stände in den lokalen IIS aus, je Stand eine Site mit eigenem App-Pool unter `C:\inetpub\swiftwaterdotnet\<stand>` und mit der Umgebung «Dev». Einmalig vorher als Administrator `deploy/iis/dev/einrichten.ps1` ausführen: Es aktiviert die Windows-Features und prüft das .NET 10 Hosting Bundle.
- `deploy-dev.ps1 -Testbase`: origin/main auf `http://localhost:8090`
- `deploy-dev.ps1 -Pr <n>`: PR n auf `http://localhost:<9000+n>`
- `deploy-dev.ps1 -All`: testbase und alle offenen PRs; `-Entfernen` löscht Site, App-Pool, Ordner und Datenbank eines Stands
- Datenbank: je Stand `SwiftwaterDev_<stand>` auf dem lokalen SQL Server (`-SqlServer`, Standard `localhost`, für Express `localhost\SQLEXPRESS`), Anmeldung mit dem Konto des App-Pools. Das Skript gibt diesem mit `sqlcmd` die Serverrolle `dbcreator`; die Anwendung legt die Datenbank beim ersten Start an. Start-Mandant `dev`.
- Ein PR ohne eigene Datenbank startet mit einer Kopie der testbase-Datenbank (Sicherung und Wiederherstellung auf demselben Server); bestehende PR-Datenbanken bleiben unberührt.
- Lokale Einstellungen in `deploy/iis/dev/dev.local.json` (Vorlage `dev.example.json`, nie einchecken, per `.gitignore` ausgeschlossen): `SqlServer`, `DatenbankPraefix`, `Umgebung`, Ports, `StartMandanten`, `PrDatenbankAusTestbase` und unter `Umgebungsvariablen` beliebige weitere Einstellungen der Anwendung (z. B. `"Datenbank__MigrationenBeimStart": "true"`). Sie gelten für testbase und alle PR-Installationen; Werte auf der Befehlszeile gehen vor.

Beide Skripte brauchen Administratorrechte. Sperrt der IIS die Abschnitte `handlers`, `webSocket` oder `requestFiltering` auf Serverebene (sonst Fehler 500.19, 0x80070021), entsperrt das Skript sie nur für die eigene Site.

## Datenbank und Mandanten
- Verbindung `ConnectionStrings:System` (Azure: von Bicep gesetzt; IIS: `appsettings.Production.json`; DEV: vom Skript gesetzt).
- Beim Start wendet die API die Migrationen an (abschaltbar mit `Datenbank:MigrationenBeimStart=false`). Das Konto braucht dafür das Recht, Schemas und Tabellen anzulegen.
- Mandanten entstehen vorerst über die Konfiguration `Plattform:StartMandanten` (Liste mit `Kennung` und `Name`, auf Azure als App-Einstellungen `Plattform__StartMandanten__0__Kennung` usw.). Bestehende Mandanten bleiben unverändert.
- Eigene Datenbank eines Mandanten: Verbindung unter einem eigenen Namen in `ConnectionStrings` hinterlegen und den Namen beim Mandanten eintragen (Werkzeug folgt mit der Verwaltung der Plattform).

## Prüfadressen
- `/api/health` – Zustand des Prozesses, ohne Datenbank (für Azure Health Check und Überwachung)
- `/api/health/bereit` – Zustand mit Datenbank
- `/api/t/<mandant>/info` – Name der Organisation
- `/api/plattform/systeminfo` – Version, Umgebung, Sprachen
- `/api/openapi/v1.json` – API-Vertrag

## GitHub ohne Bezahlplan
Das Repository ist privat, die Organisation hat keinen bezahlten GitHub-Plan. Folgen:
- **Keine Environments und kein Branch-Schutz**: Die Workflows verwenden Variablen des Repositorys; das CI prüft jeden PR, sperrt den Merge aber nicht. Vor dem Merge den grünen CI-Lauf von Hand prüfen.
- **Actions-Minuten**: 2000 Minuten pro Monat gratis auf Linux-Runnern (das CI braucht wenige Minuten je Lauf). macOS-Runner zählen zehnfach; iOS-Builds der Flutter-App (ab Etappe 5) brauchen deshalb ein öffentliches Repository oder einen Bezahlplan.
