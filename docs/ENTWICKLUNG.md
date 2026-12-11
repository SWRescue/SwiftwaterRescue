# Entwicklung

## Werkzeuge
- .NET SDK 10 (`global.json`, neuere Feature-Bänder erlaubt)
- Node.js 22 und npm
- Docker (für die lokale Datenbank und die Integrationstests)
- `dotnet tool restore` einmalig (installiert `dotnet ef` in der Version aus `.config/dotnet-tools.json`)

## Datenbank
- Lokal: `docker compose up -d sql` startet SQL Server auf `localhost:1433`; `appsettings.Development.json` verbindet sich dorthin. Das Passwort gilt nur für diesen lokalen Container.
- Beim Start wendet die API alle Migrationen an und legt die Mandanten aus `Plattform:StartMandanten` an (in Development: `dev`, «Entwicklung»). Ausprobieren: `http://localhost:5080/api/t/dev/info`.
- Anmelden im Web (`http://localhost:4200`) mit **`admin` / `Entwicklung-2026!`** (aus `Identitaet:StartKonten` in `appsettings.Development.json`): Plattform-Administration und Systemadministrator von `dev`. E-Mails ohne `Mail:Smtp:Host` landen nur als Warnung im Log.
- Integrationstests starten ihren eigenen SQL Server im Container (Testcontainers) und brauchen nur Docker.
- Neue Migration nach einer Änderung am Modell:
  `dotnet ef migrations add <Name> --project src/Modules/<Modul>/Swiftwater.<Modul>.Infrastructure --context <Modul>DbContext --output-dir Persistenz/Migrationen`
- Editor nach Wahl; `.editorconfig` und Prettier legen den Stil fest

## Täglicher Ablauf
| Was | Befehl |
|---|---|
| Backend bauen (erzeugt den OpenAPI-Vertrag) | `dotnet build` |
| Backend-Tests | `dotnet test` |
| Codestil prüfen / anwenden | `dotnet format --verify-no-changes` / `dotnet format` |
| API starten | `dotnet run --project src/Swiftwater.Api` (Port 5080) |
| Web starten | `cd web && npm start` (Port 4200, Proxy `/api` → 5080) |
| Web-Tests, Lint, Format | `npm test`, `npm run lint`, `npm run format:pruefen` |
| API-Client neu erzeugen | `npm run api:generieren` (läuft vor start/build/test/lint automatisch) |
| IIS-Paket | `pwsh deploy/iis/paket.ps1` |

## Neuer Anwendungsfall (Muster)
Beispiel ist `Plattform/Systeminfo/Abfragen`.

1. **Contracts**: Antwort als `record …Dto` mit XML-Kommentaren (landen im OpenAPI-Vertrag).
2. **Application**: Ordner `<Fachgebiet>/<Anwendungsfall>/` mit dem Befehl bzw. der Abfrage (`record`) und dem Handler (`sealed class … : IHandler<TAnfrage, TAntwort>`). Fachliche Fehler als `Fehler.Validierung(...)` usw. zurückgeben, nie werfen. Externe Dienste über Schnittstellen in `Abstraktionen/`.
3. **Registrierung** in `<Modul>Application` bzw. `<Modul>Modul`.
4. **Endpunkt** in `Swiftwater.Api/Endpunkte/<Modul>Endpunkte.cs`, mit `WithName` (wird zum Funktionsnamen im generierten Client) und `Produces<…>()`; Antwort über `.AlsAntwort()`.
5. **Tests**: Handler als Unit-Test, Endpunkt als Integrationstest.
6. `dotnet build` erzeugt `openapi/swiftwater.json` neu: mit einchecken.
7. **Web**: Zugriff über einen Service (z. B. `core/plattform/systeminfo.service.ts`), der die generierte Funktion mit `Api.invoke` aufruft.

## Aufbau des Webs
- `core/anmeldung/`: `SitzungService` (Anmelden, Erneuern, Abmelden; Erneuerungstoken im `localStorage`, Zugriffstoken nur im Speicher, Erneuerung über mehrere Tabs unter einer Web Lock), `tokenInterceptor` (setzt das Token für `api/`, erneuert bei 401 einmal) und die Wächter `angemeldet`, `abgemeldet`, `plattformAdministration`.
- `core/fehler.ts`: `fehlerSchluessel(e)` macht aus dem `code` einer ProblemDetails-Antwort den Übersetzungsschlüssel `fehler.<code>`; jeder neue Fehlercode der API braucht diesen Schlüssel in allen vier Sprachen.
- `features/organisation/`: Seiten unter `/o/:mandant`; `OrganisationKontext` lädt die eigenen Rechte und den Rechtekatalog einmal je Organisation, `darf(recht)` blendet Bereiche aus. Geprüft wird immer im Server.
- `shared/`: wiederverwendbare Teile (Kopfzeile, QR-Code, Passwortregeln) und schlanke Bausteine der Oberfläche: `sw-karte` (Abschnitt mit Titel) und `sw-meldung` (Fehler, Erfolg, Hinweis; Fehler werden sofort vorgelesen).
- Gestaltung nach dem Aussehen der PHP-Version (`web/common.css` dort): Farben als Variablen mit denselben Namen (`--bg`, `--panel`, `--line`, `--tx`, `--mut`, `--alarm`, `--ok`, `--ex`, `--in`, `--lk`, `--errtx` …) in `styles.scss`; dunkel als Standard, hell nach Einstellung des Geräts oder fest mit `<html data-theme="light|dark">`. Gemeinsame Stile: `.seite` (`.schmal`, `.breit`), `.feld`, `.knoepfe`, `button.haupt`, `button.gefahr`, `nav.reiter`, `.tabelle` mit `table.liste`, `dl.profil`. Komponenten nehmen Farben nur aus diesen Variablen.

## Rechte
Neues Recht als Konstante in `Rechte` und im `Rechtekatalog` (`Swiftwater.Identitaet.Contracts/Rechte.cs`) mit Schlüssel aus der PHP-Version und Rechtebereich, dazu Texte `recht.<schlüssel>.name`/`.erklaerung` in den Wörterbüchern. Endpunkte in der Mandantengruppe prüfen es mit `.RequireAuthorization(Policies.Recht(Rechte.…))` (mehrere Rechte: eines genügt); reine Mitgliedschaft mit `Policies.Mitglied`.

## Neues Modul
Vier Projekte unter `src/Modules/<Modul>/` nach dem Muster von `Plattform`, in `Swiftwater.slnx` aufnehmen, Infrastructure-Projekt in der API referenzieren und `Add<Modul>Modul()` in `Program.cs` aufrufen. Die Architekturtests erkennen das Modul am Namen.

Persistenz (ADR 0015):
- Daten eines Mandanten: DbContext von `MandantDbContext` ableiten (Schema = Modulname klein), `AddMandantDbContext<T>()`. Entitäten implementieren `IMandantGebunden` mit `public MandantId TenantId { get; private set; }`; Filter und Prüfungen beim Speichern kommen von der Basisklasse.
- Daten ohne Mandant (selten, mit `[Mandantenuebergreifend("Begründung")]`): `ModulDbContext`, `AddSystemDbContext<T>()`.
- Konfigurationen (`IEntityTypeConfiguration<T>`) im Namespace des DbContext, Migrationen in `Persistenz/Migrationen`, eine Klasse `…DbContextEntwurf` für `dotnet ef`.
- Endpunkte mit Mandantendaten gehören in `app.MapMandantGruppe()` (`/api/t/{mandant}/…`); sonst ist kein Mandant gesetzt und jede Abfrage schlägt fehl.

## Texte und Übersetzung
- Quellsprache Deutsch (Schweizer Rechtschreibung, «ss»), dazu Englisch, Französisch, Italienisch.
- Schlüssel nach Bereich gruppiert (`start.version`), Wörterbücher in `web/public/i18n/`.
- Jeder neue Schlüssel kommt im selben PR in alle vier Dateien. Benutzerinhalte mit `translate="no"`.
- Fehlercodes der API (`Fehler.Code`) werden in der Oberfläche unter `fehler.<code>` übersetzt.

## Bedienungsanleitung
- Kapitel in `web/public/hilfe/<sprache>/<kapitel>.md` (Deutsch vollständig, andere Sprachen optional; fehlt eines, erscheint das deutsche mit Hinweis). Bilder in `web/public/hilfe/img/`.
- Markdown-Umfang: Überschriften mit Anker `{#anker}`, Listen, Tabellen, Hinweise (`>`), fett, kursiv, Code, Links (`https:`, `#anker`, `kapitel#anker`) und relative Bilder. Alles andere erscheint als Text.
- Jede Änderung der Bedienung führt das Kapitel im selben PR nach; neue Bereiche der Verwaltung bekommen einen Abschnitt `{#route}` in `verwaltung.md`, neue Seiten einen Eintrag in `hilfeZiel` (`features/hilfe/hilfe-ziel.ts`).
- Bildschirmfotos nach sichtbaren Änderungen neu erzeugen: in `web/` `npm run build`, dann im Hauptordner `node tools/hilfe/aufnahmen.mjs` (Demo-Modus, ohne Server).

## Regeln
- Fachbegriffe deutsch, technische Begriffe englisch (Entscheid 17), Glossar im Konzept (`FACHGEBIETE.md`).
- Kommentare erklären das Warum, nicht das Was.
- Kleine PRs je Anwendungsfall, jeder mit Tests; Architekturentscheide als ADR in `docs/adr/`.
- Geheimnisse nie einchecken (`appsettings.Production.json`, Verbindungen mit Passwort).
