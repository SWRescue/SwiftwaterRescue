# Entwicklung

## Werkzeuge
- .NET SDK 10 (`global.json`, neuere Feature-Bänder erlaubt)
- Node.js 22 und npm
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

## Neues Modul
Vier Projekte unter `src/Modules/<Modul>/` nach dem Muster von `Plattform`, in `Swiftwater.slnx` aufnehmen, Infrastructure-Projekt in der API referenzieren und `Add<Modul>Modul()` in `Program.cs` aufrufen. Die Architekturtests erkennen das Modul am Namen.

## Texte und Übersetzung
- Quellsprache Deutsch (Schweizer Rechtschreibung, «ss»), dazu Englisch, Französisch, Italienisch.
- Schlüssel nach Bereich gruppiert (`start.version`), Wörterbücher in `web/public/i18n/`.
- Jeder neue Schlüssel kommt im selben PR in alle vier Dateien. Benutzerinhalte mit `translate="no"`.
- Fehlercodes der API (`Fehler.Code`) werden in der Oberfläche unter `fehler.<code>` übersetzt (ab Etappe 1).

## Regeln
- Fachbegriffe deutsch, technische Begriffe englisch (Entscheid 17), Glossar im Konzept (`FACHGEBIETE.md`).
- Kommentare erklären das Warum, nicht das Was.
- Kleine PRs je Anwendungsfall, jeder mit Tests; Architekturentscheide als ADR in `docs/adr/`.
- Geheimnisse nie einchecken (`appsettings.Production.json`, Verbindungen mit Passwort).
