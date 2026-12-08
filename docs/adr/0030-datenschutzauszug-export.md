# ADR 0030: Datenschutzauszug und Datenexport

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Personen haben nach DSG Anspruch auf Auskunft über ihre Daten (RC-07). Die Organisation muss zudem alle Daten der App exportieren können (RC-08). Passwörter, Schlüssel und Zugangstoken gehören nie dazu. Jeder Auszug und Export wird festgehalten (RC-09). Die Daten liegen in vielen Modulen, jedes mit eigenem DbContext. Die PHP-Version führte die Tabellen von Hand in `DSAR_TABLES` und die Geheimnisse in `DSAR_SECRET`.

## Entscheid
- **SharedKernel-Contract `IDatenexport`**: Jedes Modul liefert seine Tabellen und Dateien für einen `Exportumfang`, das ist eine Person oder die ganze Organisation. `Organisation` sammelt alle Registrierungen.
- **Allgemeiner Export über das EF-Modell** (`ModulDatenexport<TContext>`): `AddMandantDbContext` registriert ihn für jeden Mandanten-DbContext automatisch. Neue Tabellen sind damit ohne Nacharbeit im Export.
  - Der Mandantenfilter gilt auch hier.
  - Spalten, deren Name `Passwort`, `Kennwort`, `PushKennung`, `Hash`, `Geheimnis`, `Schluessel`, `Token`, `Secret` oder `Totp` enthält, fehlen immer.
  - Binärspalten (Sprachaufnahmen, Fotos, Dokumente) kommen als Dateien unter `dateien/` ins ZIP. Beim Export der Organisation geschieht das nur auf Wunsch.
- **Zuordnung zur Person** ohne Liste je Tabelle. Zum Auszug gehört eine Zeile:
  - wenn das Konto als Wert oder in einem Text vorkommt (z. B. `KontoId`, `ErstelltVon`, Empfängerlisten),
  - oder wenn sie über einen Fremdschlüssel auf eine solche Zeile verweist (eine Stufe).
- **Konten aus dem gemeinsamen Katalog** liefert `Identitaet` mit einem eigenen Export. Er enthält nur die Konten der Organisation, ohne Passwort, TOTP und Sitzungstoken. Für die Person kommen ihre Sitzungen und das Profilbild als Datei dazu.
- **Formate**:
  - ZIP mit `uebersicht.json`, je Tabelle JSON und CSV (Strichpunkt, UTF-8 mit BOM für Excel) und Dateien. Beim Auszug kommen `standorte.geojson` dazu (alle Zeilen mit `Breite`/`Laenge`) sowie das Profilbild.
  - PDF über PdfPig mit eingebetteter Schrift Liberation Sans (SIL OFL 1.1); die Standardschriften kennen keine Umlaute. Der Auszug zeigt je Tabelle alle Einträge, der Export der Organisation eine Übersicht mit der Anzahl Einträge je Tabelle.
- **Routen**:
  - `POST /verwaltung/datenschutz/personen/{kontoId}/auszug?format=pdf|zip` mit dem Recht `dsar`.
  - `POST /verwaltung/datenschutz/export?format=zip|pdf&dateien=` mit dem Recht `dsar_org`.
  - `GET /verwaltung/datenschutz/verlauf` mit einem der beiden Rechte.
  - Die Erstellung ist ein POST, weil sie den Verlauf und das Applikationslog schreibt.
- **Verlauf** in der Tabelle `Datenschutzauszuege` (Organisation), höchstens 200 Einträge. Ältere werden beim Hinzufügen entfernt. Die Namen werden zum Zeitpunkt der Erstellung festgehalten. Das Applikationslog erhält einen Eintrag ohne Inhalte.

## Folgen
- Eine neue Spalte mit Geheimnis muss einen der Namensteile tragen; der Integrationstest prüft die bekannten Geheimnisse.
- Der Auszug lädt alle Tabellen der Organisation und filtert im Speicher. Bei sehr grossen Organisationen (Millionen Spurpunkte) braucht er Zeit und Speicher; bei Bedarf kommt eine Vorauswahl je Tabelle dazu.
- Zuordnungen, die nur über einen Namen laufen (z. B. freie Texte), erkennt der Auszug nicht.
- Die Texte der PDF sind deutsch, Spalten- und Tabellennamen technisch.
- Gesicherte After Action Reviews kommen mit dem AAR in den Export (LO-Teil der Etappe 9).

## Verworfene Alternativen
- **Liste der Tabellen und Spalten von Hand wie in der PHP-Version**: Neue Tabellen fehlen leicht im Export, und jedes Modul müsste die Liste pflegen.
- **Export direkt per SQL über alle Schemas**: Das umgeht Mandantenfilter und Wertkonverter und bindet an SQL Server.
- **Standardschrift Helvetica**: Sie kennt weder Umlaute noch Akzente.
