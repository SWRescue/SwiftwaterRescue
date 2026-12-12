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

   Es sind **Variablen**, keine Geheimnisse: Dank OIDC gibt es kein Passwort. Bisher ohne GitHub-«Environments» (sie waren im privaten Repository nicht verfügbar); seit das Repository öffentlich ist, wären sie möglich, etwa mit Freigabe vor dem Produktivsystem.

6. Workflow **«Azure Testsystem»** von Hand starten (Actions → Run workflow). Ohne `AZURE_CLIENT_ID` wird er übersprungen.
7. Nach dem ersten Lauf des Workflows in der Datenbank als Mitglied der Admin-Gruppe ausführen, damit die API zugreifen darf. **Nötig, bevor die API startet**: Sie wendet beim Start die Migrationen an und startet ohne diese Rechte nicht (der Rauchtest des Workflows schlägt dann fehl; nach dem SQL den Workflow erneut starten):
   ```sql
   CREATE USER [swr-test-api-<kennung>] FROM EXTERNAL PROVIDER;
   ALTER ROLE db_datareader ADD MEMBER [swr-test-api-<kennung>];
   ALTER ROLE db_datawriter ADD MEMBER [swr-test-api-<kennung>];
   ALTER ROLE db_ddladmin  ADD MEMBER [swr-test-api-<kennung>];
   ```
8. Im Azure-Portal bei der Datenbank prüfen, dass beim Gratisangebot «Datenbank bis Monatsende pausieren» gewählt ist (Bicep setzt es, ADR 0013 verlangt es ausdrücklich).

9. **Erstes Konto**: Im Azure-Portal beim App Service unter «Umgebungsvariablen» einmalig eintragen und speichern (die App startet neu):
   - `Identitaet__StartKonten__0__Anmeldename`, `…__Name`, `…__Passwort` (vorläufig), `…__PlattformAdministrator` = `true`
   - Nach der ersten Anmeldung ein eigenes Passwort setzen und die Einträge wieder löschen. Bicep überschreibt die App-Einstellungen beim nächsten Lauf ohnehin.
   - Ohne `Identitaet__Token__Schluessel` erzeugt die API je Start einen Schlüssel; das reicht für das Testsystem mit einer Instanz.
   - Für «Passwort vergessen» zusätzlich `Mail__Smtp__Host`, `…__Benutzer`, `…__Passwort`, `…__Absender` (sonst schickt die API keine E-Mails).

### Wechsel auf Stufe 2
Variable `SWR_KOSTENSTUFE` auf `2` setzen und den Workflow mit «Nur Bicep» starten. Der Wechsel der Datenbank von Serverless auf Basic dauert einige Minuten.

## On-Premise auf Windows/IIS
Paket aus dem CI (Artefakt «iis-paket») oder lokal mit `deploy/iis/paket.ps1`; Installation in [deploy/iis/INSTALLATION.md](../deploy/iis/INSTALLATION.md).

### Lokales DEV-Environment (IIS)
Für Tests auf dem eigenen Rechner liefert `deploy/iis/dev/deploy-dev.ps1` gepushte Stände in den lokalen IIS aus, je Stand eine Site mit eigenem App-Pool unter `C:\inetpub\swiftwaterdotnet\<stand>` und mit der Umgebung «Dev». Einmalig vorher als Administrator `deploy/iis/dev/einrichten.ps1` ausführen: Es aktiviert die Windows-Features und prüft das .NET 10 Hosting Bundle.
- `deploy-dev.ps1 -Testbase`: origin/main auf `http://localhost:8090`
- `deploy-dev.ps1 -Pr <n>`: PR n auf `http://localhost:<9000+n>`; mehrere PRs als `-Pr 11,13`. Belegt ein anderes Programm den Port, bricht das Skript mit dessen Namen ab (dann `-PrBasisPort` anders wählen)
- `deploy-dev.ps1 -All`: testbase und alle offenen PRs; `-Entfernen` hält den App-Pool an und löscht Site, App-Pool, Ordner, Datenbank und SQL-Anmeldung eines Stands
- Datenbank: je Stand `SwiftwaterDev_<stand>` auf dem lokalen SQL Server (`-SqlServer`, Standard `localhost`, für Express `localhost\SQLEXPRESS`), Anmeldung mit dem Konto des App-Pools. Das Skript gibt diesem mit `sqlcmd` die Serverrolle `dbcreator`; die Anwendung legt die Datenbank beim ersten Start an. Start-Mandant `dev`.
- Ein PR ohne eigene Datenbank startet mit einer Kopie der testbase-Datenbank (Sicherung und Wiederherstellung auf demselben Server); bestehende PR-Datenbanken bleiben unberührt.
- Lokale Einstellungen in `deploy/iis/dev/dev.local.json` (Vorlage `dev.example.json`, nie einchecken, per `.gitignore` ausgeschlossen): `SqlServer`, `DatenbankPraefix`, `Umgebung`, Ports, `StartMandanten`, `PrDatenbankAusTestbase` und unter `Umgebungsvariablen` beliebige weitere Einstellungen der Anwendung (z. B. `"Datenbank__MigrationenBeimStart": "true"`). Sie gelten für testbase und alle PR-Installationen; Werte auf der Befehlszeile gehen vor.

Beide Skripte brauchen Administratorrechte. Sperrt der IIS die Abschnitte `handlers`, `webSocket` oder `requestFiltering` auf Serverebene (sonst Fehler 500.19, 0x80070021), entsperrt das Skript sie nur für die eigene Site.

## Datenbank und Mandanten
- Verbindung `ConnectionStrings:System` (Azure: von Bicep gesetzt; IIS: `appsettings.Production.json`; DEV: vom Skript gesetzt).
- Beim Start wendet die API die Migrationen an (abschaltbar mit `Datenbank:MigrationenBeimStart=false`). Das Konto braucht dafür das Recht, Schemas und Tabellen anzulegen.
- Organisationen (Mandanten) legt die **Plattform-Administration** auf der Seite «Plattform» an und ernennt dort ihre Systemadministration. Zum Entwickeln und Testen gibt es zusätzlich `Plattform:StartMandanten` (Liste mit `Kennung` und `Name`); bestehende Mandanten bleiben unverändert.
- Eigene Datenbank eines Mandanten: Verbindung unter einem eigenen Namen in `ConnectionStrings` hinterlegen und den Namen beim Mandanten eintragen (Werkzeug folgt mit der Verwaltung der Plattform).

## Migration aus der PHP-Version
Das Werkzeug `tools/Swiftwater.Migration` (`swr-migration`) übernimmt Organisationen aus SQLite-Dateien der PHP-Version (`api/data/*.sqlite`) in eine neue Datenbank (ADR 0012, ADR 0018). Es liest die Quellen nur und legt **nur neue Organisationen** an; besteht eine Kennung schon, bricht es ab.

1. Kopie der PHP-Datenbank je Organisation holen (nie die laufende Datei verwenden).
2. Prüfen und Paare vorschlagen:
   `dotnet run --project tools/Swiftwater.Migration -- pruefen --quelle seeland=Seeland=seeland.sqlite --quelle aare=Aare=aare.sqlite --zuordnung zuordnung.csv`
3. In `zuordnung.csv` (Semikolon, UTF-8) in der Spalte `bestaetigt` mit «ja» markieren, welche Konten dieselbe Person sind. Die PHP-Version kennt keine E-Mail-Adressen, die Vorschläge beruhen auf Anmeldename und Namen.
4. Importieren (Verbindung über die Umgebungsvariable `ConnectionStrings__System`; die Migrationen der Datenbank laufen dabei):
   `dotnet run --project tools/Swiftwater.Migration -- importieren --quelle … --zuordnung zuordnung.csv --bericht bericht.md`
5. Bericht lesen: Er nennt Anzahlen, Hinweise (z. B. unbekannte Rechte, Einstellungen späterer Etappen) und Fehler. Rückgabewert 2 bei Fehlern.

Alte Passwörter gelten weiter und werden bei der ersten Anmeldung neu gespeichert. Die Zwei-Faktor-Anmeldung bleibt eingerichtet, Wiederherstellungscodes müssen neu erzeugt werden. Zum Ausprobieren erzeugt `beispiel --ziel beispiel.sqlite [--variante 0|1]` eine Datenbank mit erfundenen Personen (Passwort `Beispiel-2026!`).

## Konten und Anmeldung
Einstellungen (IIS: `appsettings.Production.json`; Azure: App-Einstellungen mit `__` statt `:`):

| Einstellung | Bedeutung |
|---|---|
| `Identitaet:StartKonten` | Konten, die beim Start angelegt werden, falls es sie nicht gibt: `Anmeldename`, `Name`, `Email`, `Passwort` (vorläufig), `PlattformAdministrator`, `Systemadministrator` (Liste von Kennungen), `PasswortWechselNoetig` (Standard ja). Für die **erste Plattform-Administration** einer neuen Installation; das Passwort nach der ersten Anmeldung ändern und den Eintrag danach entfernen. |
| `Identitaet:Token:Schluessel` | Geheimer Schlüssel der Zugriffstoken, mind. 32 zufällige Zeichen (z. B. `openssl rand -base64 48`). Fehlt er, entsteht je Start ein neuer (nur bei einer Instanz zulässig; Clients erneuern ihr Token selbst). Auf Azure im Key Vault bzw. als App-Einstellung, nie im Repository. |
| `Identitaet:WebAdresse` | Öffentliche Adresse der Weboberfläche, z. B. `https://swiftwater.example.ch`. Nötig für die Links in «Passwort vergessen»; fehlt sie, verschickt die API keine Links. |
| `Identitaet:Plattformname` | Name in E-Mails und in der Authenticator-App (Standard «Swiftwater Rescue»). |
| `Mail:Smtp:Host`, `Port` (587), `Ssl` (ja, STARTTLS), `Benutzer`, `Passwort`, `Absender` | Versand von E-Mails. Ohne `Host` verschickt die API nichts und schreibt eine Warnung ins Log. |

- Sitzungen: im Browser 90 Tage, in der App 180 Tage ohne Nutzung gültig; Zugriffstoken 15 Minuten.
- Bremsen: 5 Fehlversuche je Konto, 30 je IP-Adresse innert 15 Minuten. Die Bremse je IP-Adresse und laufende Zwei-Faktor-Anmeldungen liegen im Speicher der Instanz: Mehrere Instanzen brauchen Sticky Sessions (ADR 0016).
- Hinter einem Reverse Proxy muss die API die Adresse des Clients aus `X-Forwarded-For` übernehmen (`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, auf Azure von Bicep gesetzt). IIS mit dem ASP.NET Core Module braucht das nicht.
- Kann sich niemand mehr anmelden (z. B. Passwort der Plattform-Administration verloren): `Identitaet:StartKonten` mit einem **neuen** Anmeldenamen eintragen und die Anwendung neu starten.

## Push und Echtzeit
Echtzeit (SignalR, ADR 0019) läuft im Prozess der API unter `/api/t/<mandant>/echtzeit` und braucht WebSockets: auf Azure von Bicep eingeschaltet, auf IIS das Windows-Feature «WebSocket-Protokoll» (`deploy/iis/dev/einrichten.ps1` bzw. [INSTALLATION.md](../deploy/iis/INSTALLATION.md)). Ohne WebSockets weicht SignalR auf Server-Sent Events bzw. Long Polling aus; fällt die Verbindung ganz aus, fragt die Oberfläche alle 15 s ab. Bei mehreren Instanzen der API ist ein Backplane nötig (noch nicht eingerichtet).

Push läuft über das bestehende Firebase-Projekt (Firebase Cloud Messaging, HTTP v1), für Web und App:

| Einstellung | Bedeutung |
|---|---|
| `Push:Firebase:DienstkontoDatei` | Pfad zur JSON-Datei des Firebase-Dienstkontos (Firebase-Konsole → Projekteinstellungen → Dienstkonten). Ausserhalb des Webroots ablegen, nur für das Konto des App-Pools lesbar. **Geheim, nie ins Repository.** |
| `Push:Firebase:DienstkontoJson` | Alternativ der Inhalt der Datei (Azure: App-Einstellung `Push__Firebase__DienstkontoJson` bzw. Key Vault). Geht der Datei vor. |
| `Push:Firebase:Web:<feld>` | Öffentliche Web-Konfiguration der Firebase-App (`apiKey`, `authDomain`, `projectId`, `messagingSenderId`, `appId`). Nicht geheim. |
| `Push:Firebase:VapidSchluessel` | Öffentlicher Schlüssel für Web-Push (Firebase-Konsole → Cloud Messaging → Web-Push-Zertifikate). Nicht geheim. |

- Ohne Dienstkonto ist Push aus (`/api/push/konfiguration` meldet `aktiv: false`); Alarme erscheinen dann nur in der offenen App. Fehler beim Versand stehen im Log der Anwendung, ungültige Tokens werden entfernt.
- Web-Push braucht HTTPS und auf iPhone/iPad eine zum Home-Bildschirm hinzugefügte App (ab iOS 16.4).
- Prüfen: Seite «Einsätze» → «Benachrichtigungen» → «Einschalten», dann «Testalarm an mich».

## Geodaten
Gewässernetz und Objekte am Gewässer (ADR 0020) holt die API aus den Quellen, die die Plattformadministration unter «Plattform → Geodaten-Quellen» einschaltet und ordnet. Die Verbindungsangaben stehen nur in der Konfiguration:

| Einstellung | Bedeutung |
|---|---|
| `ConnectionStrings:PostGis` | Verbindung zur eigenen PostGIS-Datenbank (Npgsql). **Geheim**, nur App-Einstellung bzw. Key Vault. |
| `Geodaten:PostGis:Tabelle`, `ObjektTabelle` | Tabellen der Wasserläufe und der Objekte (Standard `sw_waterways`, `sw_features`). |
| `Geodaten:PostGisApi:Adresse`, `Layer`, `ObjektLayer` | Adresse und Layer der PostGIS-API. |
| `Geodaten:PostGisApi:Schluessel` | API-Key der PostGIS-API. **Geheim.** |
| `Geodaten:InterneAdressenErlaubt` | Quellen im internen Netz erlauben (Standard aus; nur für Tests und eigene Server im lokalen Netz). |
| `Lage:EigeneKarte` | Adresse der eigenen PMTiles-Karte (relativ oder `https`); leer = nicht angeboten. |

- Ohne eingerichtete Quelle fragt die Oberfläche Overpass direkt vom Gerät ab und meldet das Ergebnis für die Statistik.
- Prüfen: «Plattform → Geodaten-Quellen» → «Testen» (fragt 5 km um Bern ab), danach steht die Quelle in der Statistik.

## Umwelt
Messdaten des BAFU (ADR 0021) holt die API für alle Mandanten gemeinsam und hält sie zwischen. Ausgehende Verbindungen: `api.existenz.ch` und `www.hydrodaten.admin.ch` (Messstationen), `opendata.adsb.fi` und `api.adsb.lol` (Helikopter). Alle ohne Schlüssel.

| Einstellung | Bedeutung |
|---|---|
| `Umwelt:Schnittstelle` | Schnittstelle api.existenz.ch verwenden (Standard ein). |
| `Umwelt:Webseite` | Daten der Karte auf hydrodaten.admin.ch für Gefahrenstufe, Einordnung und als Ersatz (Standard ein). |
| `Umwelt:ZwischenspeicherS` | Messwerte zwischenspeichern in Sekunden (Standard 300; das BAFU misst alle 10 Minuten). |
| `Umwelt:Unwetter` | Unwetterwarnungen von MeteoSchweiz über MeteoAlarm abrufen (Standard ein). |
| `Umwelt:UnwetterAdresse` | Feed der Warnungen (Standard `https://feeds.meteoalarm.org/api/v1/warnings/feeds-switzerland`); der Server muss diesen Host erreichen. |

- Fliessgeschwindigkeit (PA-09, PA-10, PA-12): Kennlinien rechnet ein Hintergrunddienst aus der BAFU-Datenplattform `data.bafu.admin.ch` (GraphQL: Stationen, Flussvermessung, Stundenwerte), die Abflussvorhersage kommt von `www.hydrodaten.admin.ch/plots/q_forecast/…`. Kennlinien älter als 30 Tage erneuert der Dienst nachts (1 bis 5 Uhr Schweizer Zeit, je Lauf höchstens 3). Ohne Erreichbarkeit von `data.bafu.admin.ch` bleiben Kennlinien leer («BAFU-Datenplattform nicht erreichbar») und das Fenster zeigt keine Vorhersage; die Lagekarte funktioniert weiter.
- Stand der Quellen: «Sicherheit und Umwelt» in der Verwaltung der Organisation (Messstationen und ADS-B).
- Helikopter: Quellen, Filter und Umkreis stellt jede Organisation ein; fallen alle Quellen aus, pausiert die Abfrage 20 s.

## Kommunikation
Funk, E-Mail-Alarm und Erreichbarkeit (ADR 0022) stellt jede Organisation in der Verwaltung unter «Konnektivität» bzw. «Erreichbarkeit» ein.

| Einstellung | Bedeutung |
|---|---|
| `DataProtection:Pfad` | Ordner für die Schlüssel von ASP.NET Data Protection. Damit verschlüsselt die API Postfach-Passwort, LiveKit-Geheimnis und Schlüssel der Transkription. **Muss dauerhaft und für alle Instanzen gleich sein**, sonst sind gespeicherte Geheimnisse nach einem Neustart unlesbar und müssen neu eingegeben werden. Nur für das Konto des App-Pools lesbar, nie im Repository. |
| `Kommunikation:InterneAdressenErlaubt` | Nur Entwicklung und Tests: Postfach, Medienserver und Transkription auch im internen Netz erlauben (Standard aus). |
| `Einsatzkonfiguration:InterneAdressenErlaubt` | Routingdienst für die Eintreffzeit (OSRM, Valhalla) auch im internen Netz erlauben, z. B. für einen eigenen OSRM-Server neben der API (Standard aus). |

- **Medienserver**: Für Live-Konferenzen braucht es einen eigenen [LiveKit](https://livekit.io)-Server (selbst betrieben oder LiveKit Cloud). Adresse (`wss://…`), API-Schlüssel und Geheimnis trägt die Organisation ein; «Medienserver testen» prüft die Anmeldung. Ohne Medienserver gibt es nur Durchsagen.
- **Routingdienst** (optional): Für die Eintreffzeit über die Strasse trägt die Organisation unter «Status» einen OSRM- oder Valhalla-Server ein. Der Server schickt ihm Start- und Zielkoordinaten der Einsatzkräfte, höchstens einmal pro Minute und Person. Die Datenschutzerklärung der Organisation muss den Dienst nennen. Ohne Routingdienst gilt die Luftlinie mal Umwegfaktor.
- **Ortschaften für Fahrten** (EK-05): Erkennt der Server eine Fahrt, fragt er Start- und Endpunkt beim Ortschaftenverzeichnis von swisstopo (`api3.geo.admin.ch`, fest, ohne Schlüssel) ab und schreibt nur die Ortschaft ins Einsatzlog. Ohne Antwort steht die Fahrt ohne Ort im Log. Die Datenschutzerklärung der Organisation muss den Dienst nennen.
- **Transkription**: Dienst mit OpenAI-kompatibler Schnittstelle (`/audio/transcriptions`), z. B. OpenAI oder ein eigener Whisper-Server.
- **E-Mail-Alarm**: Postfach über IMAP (SSL/TLS oder STARTTLS) oder Weiterleitung der rohen E-Mail an den Webhook. «Neuen Schlüssel erzeugen» zeigt die Adressen von Webhook und Cron-Job einmal an.
- **Cron-Job**: `POST https://<server>/api/t/<mandant>/faelligkeiten/cron?schluessel=<schlüssel>` jede Minute. Er ruft das Postfach ab und sendet stillen Test und Probealarm, auch wenn niemand die App offen hat. Ohne Cron-Job erledigen das die offenen Apps und Seiten.
- Ausgehende Verbindungen nur zu den eingetragenen Adressen, nur auf öffentliche IP-Adressen.

## Dokumente und Fotos
- Hochgeladene Dateien liegen in der Datenbank (Schema `dokumente`); die Grösse je Datei (höchstens 100 MB) und der Speicher je Organisation stehen in der Verwaltung «Ablage», der Speicher je Einsatz für Fotos in «Fotos». Die Datenbank und die Sicherung entsprechend bemessen.
- Die API hebt die Grenze für den Body je Anfrage auf die eingestellte Dateigrösse an. Unter IIS zusätzlich `requestLimits maxAllowedContentLength` (Byte) in `web.config` mindestens so gross setzen, sonst antwortet IIS mit 413; ebenso `client_max_body_size` bzw. die Grenze eines Reverse Proxy.
- Links für Externe zeigen auf `/gast/dokumente/<Organisation>/<Token>` der Web-App.

## Native App (CI)
Der Workflow `mobile.yml` läuft bei Änderungen in `mobile/`: `flutter analyze`, `flutter test`, dann Android-APK (Linux) und iOS-IPA (macOS) **ohne Signatur** als Artefakte des Laufs. Signaturschlüssel, Firebase-Angaben der App und Zugänge zu App Store Connect und Google Play kommen später nur als Secrets dazu, nie ins Repository.

## Versionen und Release
- Die Versionsnummer steht in der Datei `VERSION` (MAJOR.MINOR.PATCH) und gilt für Server, Web und App.
- Ein Release entsteht nur über den Workflow «Release» (Actions → Release → Run workflow auf `main`, Stufe patch, minor oder major). Er erhöht `VERSION`, ergänzt `web/public/aenderungen.json` mit den Commits seit dem letzten Release («Was ist neu»), setzt den Tag `vX.Y.Z`, erstellt das GitHub-Release und startet die App-Pipeline auf dem Tag.
- Zwischen zwei Releases trägt jedes Deployment den Abstand zum letzten Tag und den Commit (`1.2.3+4.abcdef0`); angemeldete Personen sehen ihn auf dem Testsystem in der Versionszeile.
- Nach jedem Deployment mit neuer Version steht «Version a → b» im Applikationslog jeder Organisation.
- Offene Browser zeigen nach einem Deployment innert 5 Minuten «Neue Version verfügbar».

## Prüfadressen
- `/api/health` – Zustand des Prozesses, ohne Datenbank (für Azure Health Check und Überwachung)
- `/api/health/bereit` – Zustand mit Datenbank
- `/api/t/<mandant>/info` – Name der Organisation
- `/api/push/konfiguration` – öffentliche Push-Konfiguration (`aktiv` zeigt, ob ein Dienstkonto eingerichtet ist)
- `/api/plattform/systeminfo` – Version, Kennung des Deployments, Sprachen; angemeldet ausserhalb der Produktion auch der Stand (Commit, Umgebung)
- `/api/openapi/v1.json` – API-Vertrag

## GitHub ohne Bezahlplan
Das Repository ist öffentlich, die Organisation hat keinen bezahlten GitHub-Plan. Folgen:
- **Environments und Branch-Schutz** sind in öffentlichen Repositories auch ohne Bezahlplan verfügbar, aber noch nicht eingerichtet: Die Workflows verwenden Variablen des Repositorys; das CI prüft jeden PR, sperrt den Merge aber nicht. Vor dem Merge den grünen CI-Lauf von Hand prüfen. Empfehlung: Branch-Schutz für `main` mit Pflicht-Check «CI».
- **Actions-Minuten**: Für öffentliche Repositories sind Standard-Runner (Linux, Windows, macOS) gratis und ohne Minutenlimit; iOS-Builds der Flutter-App (ab Etappe 5) laufen auf macOS-Runnern.
- **Öffentlich heisst**: Code, Issues, PRs und Logs der Workflows sind für alle lesbar. Geheimnisse nur als Secrets bzw. über OIDC, nie in Dateien oder Ausgaben; Workflows aus Forks erhalten keine Secrets.
