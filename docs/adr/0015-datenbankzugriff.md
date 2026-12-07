# ADR 0015: Datenbankzugriff, Mandantenfilter und Migrationen

Status: vorgeschlagen (07.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
ADR 0003 und 0004 legen MSSQL, ein Schema je Modul, `TenantId` in jeder Tabelle und die wahlweise eigene Datenbank je Mandant fest. Etappe 1 setzt das um; dabei fallen Entscheide an, die alle späteren Module übernehmen.

## Entscheid
- **Zwei Arten von DbContext** im gemeinsamen Projekt `Swiftwater.Infrastructure`:
  - `ModulDbContext` für Daten ohne Mandant (Katalog, Konten), immer in der gemeinsamen Datenbank, registriert mit `AddSystemDbContext<T>()`.
  - `MandantDbContext` für Daten eines Mandanten, registriert mit `AddMandantDbContext<T>()`. Die Verbindung kommt je Anfrage aus dem Mandanten (gemeinsam oder eigene Datenbank).
- **Globaler Filter** in `MandantDbContext` auf `TenantId` für jede Entität mit `IMandantGebunden`. Der Filter liest den Mandanten je Abfrage aus dem Kontext. **Ohne Mandanten schlägt jede Abfrage fehl** (statt alle Daten zu liefern). Beim Speichern erhalten neue Einträge den aktuellen Mandanten; Einträge eines anderen Mandanten zu schreiben, bricht ab, auch wenn der Filter umgangen wurde.
- **Der Mandant einer Anfrage** wird nur in der Routengruppe `/api/t/{mandant}` gesetzt (Middleware `MandantAufloesung`, damit Policies den Mandanten kennen; ADR 0016). Unbekannte, ungültige und gesperrte Mandanten ergeben dasselbe 404 mit Code `mandant.nicht_gefunden`. Ein Mandant darf innerhalb einer Anfrage nicht wechseln.
- **Eigene Datenbank**: Der Katalog speichert nur den **Namen** der Verbindung (`ConnectionStrings:<Name>`), nie die Verbindung selbst. Zugangsdaten bleiben in der Konfiguration bzw. im Key Vault und gelangen nie in die Datenbank.
- **Migrationen** mit `dotnet ef`, je DbContext im Ordner `Persistenz/Migrationen`, Verlaufstabelle `__EFMigrationsHistory` im Schema des Moduls. Beim Start wendet `MigrationenBeimStart` sie an: zuerst die Systemdaten, dann die Mandantendaten in der gemeinsamen und in jeder eigenen Datenbank. Schlägt eine Migration fehl, startet die Anwendung nicht. Abschaltbar mit `Datenbank:MigrationenBeimStart = false`, falls später das Deployment migriert.
- **Zwei Gesundheitsprüfungen**: `/api/health` prüft nur den Prozess und berührt die Datenbank nie (Azure ruft ihn jede Minute auf; sonst pausiert die Serverless-Datenbank nie, ADR 0013). `/api/health/bereit` prüft zusätzlich die Datenbank.
- **Start-Mandanten** aus der Konfiguration (`Plattform:StartMandanten`) werden beim Start angelegt, falls es sie nicht gibt: für das Entwickeln und Tests. Im Betrieb legt die Plattform-Administration die Organisationen an (ADR 0016).
- **Tests** gegen einen echten SQL Server im Container (Testcontainers), eine Datenbank je Testklasse. Die Mandantentrennung hat eigene Tests (`MandantentrennungTests`).

## Folgen
- Jedes neue Modul mit Mandantendaten: DbContext von `MandantDbContext` ableiten, Entitäten mit `IMandantGebunden` (`public MandantId TenantId { get; private set; }`), `AddMandantDbContext<T>()`, erste Migration erzeugen. Filter und Prüfungen kommen ohne weiteren Code.
- Die Konten der Datenbank brauchen das Recht, Schemas und Tabellen anzulegen (Azure: `db_ddladmin`; IIS: Besitzer der Datenbank oder `dbcreator`).
- Tests brauchen Docker.

## Verworfene Alternativen
- **Ein DbContext für alles**: verwischt die Grenzen der Module (ADR 0002).
- **Filter mit festem Wert beim Bau des Modells**: EF Core speichert das Modell zwischen; der Mandant muss je Abfrage gelesen werden.
- **Migrationen nur im Deployment**: für IIS-Installationen ohne Werkzeuge umständlich; bleibt über die Einstellung möglich.
