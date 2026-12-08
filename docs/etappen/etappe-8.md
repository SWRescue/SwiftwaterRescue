# Etappe 8: Vorbereitung und Dokumente

Ziel laut Konzept: **Konzepte, Checklisten, Übungen, Ablage, Fotos**. Die Etappe kommt in zwei aufbauenden PRs: 8a Dokumente und Fotos, 8b Vorbereitung (Checklisten, Übungen, Einsatzkonzepte). Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0023](../adr/0023-dokumente-fotos.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Ablage | Seite «Dokumente» für alle Mitglieder: Ordnerbaum, Startseite mit Abschnitten (zu bestätigen, Favoriten, Standorte, zuletzt, Ordner, neu), Einträge als Datei mit Versionen, Seite oder Link | DO-01, DO-02, DO-09 | 8a umgesetzt |
| 2 | Zugriff | Lesen, Redaktion und Vorschlagen je Ordner (alle, Einsatzgruppen, Benutzerrollen), vererbt auf Unterordner | DO-03 | 8a umgesetzt |
| 3 | Suche | Volltext aus PDF (je Seite), Text und CSV; Titel und Beschreibung | DO-05 | 8a umgesetzt |
| 4 | Lesebestätigung | Pflicht für alle oder Gruppen, Frist mit Erinnerung über Fälligkeiten, neue Version (wahlweise nur wesentliche), Übersicht und «Erinnern» | DO-06 | 8a umgesetzt (ohne Fähigkeit, CSV) |
| 5 | Vorschläge | Neues Dokument, neue Version oder Hinweis mit Datei; Eingang der Redaktion mit Antwort | DO-07 | 8a umgesetzt |
| 6 | Verwaltung «Ablage» | Ordner mit Reihenfolge, Zugriff und Teilbarkeit; Dateitypen, Grössen, Versionen, Abschnitte, Vorgaben für Externe (Recht `docs`) | DO-10, DO-14 | 8a umgesetzt (ohne Ziehen, Mehrfach-Upload) |
| 7 | Dokumente für Externe | Link und QR-Code je Dokument im Einsatz, Rücknahme, Abrufe je Stunde, Gastseite ohne Anmeldung, Einsatzlog | DO-11 | 8a umgesetzt (ohne Funk-Gastseite) |
| 8 | Fotos | Seitenfenster «Fotos» in der Lagekarte: Aufnahme mit Bemerkung, Standort und Richtung (abwählbar), Verkleinern auf dem Gerät, Kartenebene, Bemerkung ändern, Löschen mit Einsatzlog | FO-01, FO-02, FO-04, FO-05, FO-07 | 8a umgesetzt |
| 9 | Verwaltung «Fotos» | Speicher je Einsatz, Kantenlänge, JPEG-Qualität (Recht `cfg_func`) | FO-08 | 8a umgesetzt |
| 10 | Checklisten | | CL-01 bis CL-11 | 8b offen |
| 11 | Übungen | | UE-01 bis UE-09 | 8b offen |
| 12 | Einsatzkonzepte | | KZ-01 bis KZ-11 | 8b offen |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
- **Seiten als Text**: Seiten werden vorerst als Text mit Zeilenumbrüchen gezeigt; Markdown mit Bildern (DO-02) folgt.
- **Standorte und Einsätze** (DO-04): Die Zuordnung speichert der Server; Auswahl im Formular und Anzeige beim Standort folgen mit der Überarbeitung der Standorte.
- **Offline** (DO-08) und die **native App** (DO-13, FO-11) folgen mit der nativen Oberfläche; die API ist bereit.
- **Fotos ohne Verbindung** (FO-03): Der Server nimmt Fotos bis 24 Stunden nach der Aufnahme und bis zum Einsatzende an; die Warteschlange im Gerät folgt.
- **Blickrichtung**: Im Web aus dem GPS (`heading`), der Kompass kommt mit der nativen App.
- **Datenschutz, AAR und Lagebild** (DO-12, FO-06, FO-09, FO-10) mit Etappe 9, Demo mit Etappe 10.

## Tests
- Einheitstests `Swiftwater.Dokumente.Tests`: Zugriff je Ordner, Suche, Lesebestätigung mit Fristen, Vorschläge, Dateitypen und Grössen, Bereinigen von JPEG, Freigaben mit Abrufgrenze.
- Integrationstests `DokumenteTests`: Ablage mit Hochladen, Suche und Bestätigung, Fotos im Einsatz, Freigabe für Externe mit Gastabruf.
- Architekturtest `Vertragstypen_haben_eindeutige_Namen`: OpenAPI kennt keine Namensräume, gleiche Namen in zwei Modulen überschreiben sich.
- Web: `dokumente.spec.ts` (Ordnerbaum, Teilbarkeit, Grössen, sichere Links, Gastadresse, Bildmasse, Base64).

## Offen nach Etappe 8a
- DO-02 (Markdown), DO-04 (Anzeige), DO-06 (Fähigkeit, CSV), DO-08 (offline), DO-09 (je Einsatztyp, je Person), DO-11 (Funk-Gastseite), DO-12 (Etappe 9/10), DO-13 (native App), DO-14 (Ziehen, Mehrfach-Upload, Überprüfung fällig).
- FO-03 (Warteschlange), FO-04 (Blickkegel, Zähler), FO-05 (Blättern, Navigieren), FO-06, FO-09, FO-10 (Etappe 9), FO-11 (native App, Demo).
- Vorbereitung (8b): CL, UE, KZ.
