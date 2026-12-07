# Swiftwater Rescue (Neubau) – Projektkontext für Claude Code

Sprache: Code-Kommentare, Commits, Dokumentation und Kommunikation auf Deutsch (Schweizer Rechtschreibung, «ss» statt «ß»). **Fachbegriffe im Code deutsch, technische Begriffe englisch** (`EinsatzStartenHandler`, `IDateiAblage`, `MandantId`).

## Zweck und Grundlage
Neubau der Plattform aus `freakinChuck/SwiftwaterRescueApp` (PHP, Vanilla JS, Flutter) auf **ASP.NET Core (.NET 10 LTS)** und **Angular**, Issue #315. Fachliche Spezifikation sind `docs/REQUIREMENTS.md` und `docs/TECHNIK.md` der PHP-Version; der PHP-Code ist Referenz für Sonderfälle, nicht Vorlage der Struktur. Konzept: `docs/konzepte/315/` dort; ADRs und Paritätsliste hier in `docs/`.

## Arbeitsweise
- Claude setzt um, der Auftraggeber prüft. **Kleine PRs je Anwendungsfall**, jeder mit Tests.
- Architekturentscheide als ADR in `docs/adr/` (nächste Nummer, Liste in `docs/adr/README.md`).
- Jede umgesetzte Anforderung in `docs/PARITAET.md` von «offen» auf «umgesetzt» setzen.
- Etappen und Reihenfolge der Module: `FACHGEBIETE.md` des Konzepts; nicht vorgreifen.
- Keine neue Fachlichkeit während des Neubaus (Nicht-Ziel des Konzepts).

## Struktur und Muster
Siehe `README.md` und `docs/ENTWICKLUNG.md` (Abschnitt «Neuer Anwendungsfall»). Kurz:
- Modularer Monolith, je Modul `Domain`, `Application` (Slices `<Fachgebiet>/<Anwendungsfall>/`), `Infrastructure`, `Contracts`. Module sprechen nur über `Contracts` miteinander; Architekturtests prüfen das.
- Fachliche Fehler als `Result`/`Fehler` mit stabilem Code, nie als Ausnahme. Handler `sealed`, über `IHandler<,>`.
- Jede Entität eines Mandanten implementiert `IMandantGebunden` (`TenantId`); Ausnahmen mit `[Mandantenuebergreifend("Begründung")]`.
- Datenbank nach ADR 0015: Mandantendaten über `MandantDbContext` (globaler Filter), Endpunkte dazu nur in `MapMandantGruppe()` (`/api/t/{mandant}`); Schemaänderungen nur als EF-Migration (`dotnet ef migrations add`), nie von Hand.
- Zeit nur über `TimeProvider`, gespeichert in UTC; Einheiten in SI (m/s, m).
- Rechte immer serverseitig (Policies ab Etappe 1); das Frontend blendet nur aus.
- Externe Dienste hinter Schnittstellen in `Application`, Adapter in `Infrastructure`; gleicher Code auf Azure und IIS (ADR 0008).
- Protokoll nie mit Passwörtern, Schlüsseln, Standorten oder Einsatzinhalten.

## Vor jedem Commit
- `dotnet build` (erzeugt `openapi/swiftwater.json`, mit einchecken), `dotnet test` (braucht Docker), `dotnet format --verify-no-changes`.
- In `web/`: `npm run lint`, `npm test`, `npm run format:pruefen`.
- Neue Texte in allen vier Wörterbüchern `web/public/i18n/{de,en,fr,it}.json`.

## Konventionen Web
- Standalone Components, Signals, `OnPush`, Präfix `sw-`. Ordner `core/` (API, i18n, Konfiguration), `shared/` (Bausteine), `features/<bereich>/` (nachgeladen).
- API nur über den generierten Client (`core/api/generiert/`, nie von Hand ändern) und einen Service je Fachgebiet.
- Eingabefelder am Handy mindestens 16 px; die Einsatz-App scrollt und zoomt als Seite nie.
- Benutzerinhalte mit `translate="no"`.

## Geheimnisse
Nie einchecken: `appsettings.Production.json`, Verbindungen mit Passwort, Schlüssel. Azure-Zugang über OIDC (Variablen des Repositorys, siehe `docs/BETRIEB.md`).
