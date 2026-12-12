# ADR 0014: Technische Entscheide des Grundgerüsts (Etappe 0)

Status: vorgeschlagen (07.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 0 legt Struktur, Werkzeuge und Muster fest, die alle späteren Module übernehmen. Die Entscheide hier sind klein, aber teuer zu ändern, sobald viele Module darauf aufbauen.

## Entscheid

**Backend**
- **Eigene Handler-Schnittstelle** `IHandler<TAnfrage, TAntwort>` im SharedKernel statt MediatR. MediatR ist seit 2025 kommerziell lizenziert; der eigene Weg ist wenige Zeilen gross und für den Auftraggeber ohne Bibliothekswissen lesbar. Querschnitt (Rechte, Validierung, Protokoll, Transaktion) kommt in Etappe 1 als Dekorator um die Handler.
- **`Result`/`Fehler` statt Ausnahmen** für fachliche Fehler. Jeder `Fehler` hat einen stabilen `Code` (z. B. `sprache.unbekannt`), den die Oberfläche übersetzt. Die API macht daraus `ProblemDetails` mit `code` in den Erweiterungen. Unerwartete Ausnahmen werden protokolliert und ohne Details als 500 beantwortet.
- **`TimeProvider`** von .NET statt eigener Uhr-Schnittstelle; in Tests `FakeTimeProvider`.
- **Minimal APIs**, Endpunkte je Modul in `Swiftwater.Api/Endpunkte/<Modul>Endpunkte.cs`. Alles unter `/api`, das keine Route trifft, ist ein 404 als ProblemDetails, nie die Angular-Seite.
- **OpenAPI beim Build** erzeugt (`Microsoft.Extensions.ApiDescription.Server`) nach `openapi/swiftwater.json`, eingecheckt; das CI bricht ab, wenn die Datei nicht zum Code passt.
- **Zentrale Paketversionen** (`Directory.Packages.props`), **Warnungen als Fehler**, Analyzer `latest-recommended`, Codestil über `.editorconfig` und `dotnet format`.
- **Tests mit xUnit v3** auf der **Microsoft.Testing.Platform** (`global.json`), Architekturtests mit **NetArchTest**. Die Architekturtests finden Module über den Namen `Swiftwater.<Modul>.<Schicht>`; ein neues Modul ist damit ohne Anpassung der Tests abgedeckt.
- **Telemetrie** nach Application Insights nur, wenn `APPLICATIONINSIGHTS_CONNECTION_STRING` gesetzt ist; On-Premise bleibt es beim normalen Protokoll.

**Web**
- **Angular 22** mit Standalone Components, Signals, zoneless und `OnPush`; Tests mit **Vitest** (Standard von Angular), Lint mit **angular-eslint**, Formatierung mit **Prettier**. Präfix der Komponenten `sw-`.
- **API-Client generiert** mit `ng-openapi-gen` aus `openapi/swiftwater.json` nach `src/app/core/api/generiert/` (nicht eingecheckt, wird vor `start`, `build`, `test` und `lint` erzeugt). Zugriffe kapselt je Fachgebiet ein Service in `core/` bzw. im Feature.
- **Übersetzung mit Transloco**, Wörterbücher in `web/public/i18n/<sprache>.json`. Startsprache: gespeicherte Wahl, sonst Browser, sonst Deutsch; fehlende Texte fallen auf Deutsch zurück.
- **Laufzeitkonfiguration** `config.json` neben `index.html` (`apiBasis` und `system` für die App-Symbole je System, RB-11). Derselbe Build läuft so auf Azure (Static Web Apps, API unter eigener Adresse) und auf IIS (gleiche Adresse, `apiBasis` leer).

**Auslieferung**
- **Azure** (Testsystem): Bicep in `deploy/azure/`, Bereitstellung aus GitHub Actions mit **OIDC** (kein gespeichertes Passwort), Datenbank nur mit **Entra-ID-Anmeldung** und verwalteter Identität der App, Blob Storage ohne Schlüsselzugriff.
- **IIS**: ein Paket mit API und Weboberfläche in einer Site (`deploy/iis/paket.ps1`). Die API liefert die Angular-Dateien mit `UseStaticFiles` aus, weil sie erst beim Paketieren dazukommen.

## Folgen
- Neue Module folgen dem Muster des Moduls `Plattform` (Domain, Application, Infrastructure, Contracts; Slice-Ordner `Fachgebiet/Anwendungsfall/`).
- Vor jedem Commit lokal `dotnet build` (erzeugt den OpenAPI-Vertrag) und im Ordner `web` `npm run lint`, `npm test`.

## Verworfene Alternativen
- **MediatR**: Lizenz und zusätzliche Abstraktion ohne Nutzen in dieser Grösse.
- **NSwag/Kiota** für den TypeScript-Client: ng-openapi-gen erzeugt Angular-nahen Code ohne Laufzeitbibliothek.
- **Build je Umgebung** (`environment.ts`): ein Build für Azure und IIS ist einfacher zu prüfen.
