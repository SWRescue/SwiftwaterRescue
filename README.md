# Swiftwater Rescue

Plattform für Einsatzgruppen der Wasserrettung: Alarmierung, Koordination und Lageübersicht bei Einsätzen. Dieses Repository ist der **Neubau auf ASP.NET Core und Angular** (Issue #315 im Repository `freakinChuck/SwiftwaterRescueApp`). Die bisherige PHP-Version bleibt dort, bis der Neubau die vollständige Parität erreicht.

## Stand
**Etappe 0 – Grundgerüst**: Lösungsstruktur, Muster eines Moduls (`Plattform`), Architektur- und Integrationstests, Angular-Hülle mit Übersetzung, CI, Azure-Umgebung (Bicep) und IIS-Paket. 

**Etappe 1 – Plattform und Identität** (umgesetzt, Abnahme offen; [docs/etappen/etappe-1.md](docs/etappen/etappe-1.md)): Datenbank und Mandantentrennung, Konten mit Anmeldung, Sitzungen je Gerät, Passwort und Zwei-Faktor-Anmeldung, Benutzerrollen und Rechte, Plattform-Administration, Weboberfläche dazu.

Übersicht aller Etappen in [docs/etappen/README.md](docs/etappen/README.md).

Fortschritt je Anforderung in [docs/PARITAET.md](docs/PARITAET.md).

## Aufbau
```
src/
  Swiftwater.Api/              Host: Endpunkte, Fehlerbehandlung, OpenAPI
  Swiftwater.SharedKernel/     Basistypen: Result, Fehler, Entity, MandantId, IHandler
  Swiftwater.Infrastructure/   gemeinsame Technik (Zeit, Telemetrie; später EF, Mandanten, Ablage, Push)
  Modules/<Modul>/
    Swiftwater.<Modul>.Domain/          Fachmodell, ohne Technik
    Swiftwater.<Modul>.Application/     Anwendungsfälle als Slices: <Fachgebiet>/<Anwendungsfall>/
    Swiftwater.<Modul>.Infrastructure/  Adapter und Registrierung
    Swiftwater.<Modul>.Contracts/       öffentliche Schnittstelle für andere Module und die API
tests/                         Unit-, Architektur- und Integrationstests
web/                           Angular: core/ (API, i18n, Konfiguration), shared/, features/
openapi/swiftwater.json        API-Vertrag (beim Build erzeugt, eingecheckt)
deploy/azure/                  Bicep für das Testsystem
deploy/iis/                    Paket und Anleitung für Windows/IIS
docs/                          ADRs, Paritätsliste, Entwicklung, Betrieb
```

## Schnellstart
Voraussetzungen: .NET SDK 10, Node.js 22, Docker.

```bash
docker compose up -d sql           # lokale Datenbank
dotnet tool restore                # dotnet ef
dotnet build                       # baut alles und erzeugt openapi/swiftwater.json
dotnet test                        # alle Tests
dotnet run --project src/Swiftwater.Api   # API auf http://localhost:5080

cd web
npm ci
npm start                          # Oberfläche auf http://localhost:4200, /api geht an die API
```

Mehr in [docs/ENTWICKLUNG.md](docs/ENTWICKLUNG.md), Betrieb auf Azure und IIS in [docs/BETRIEB.md](docs/BETRIEB.md), Entscheide in [docs/adr/](docs/adr/README.md).

## Lizenz
MIT, siehe [LICENSE](LICENSE).
