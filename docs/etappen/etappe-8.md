# Etappe 8: Vorbereitung und Dokumente

Ziel laut Konzept: **Konzepte, Checklisten, Übungen, Ablage, Fotos**. Die Etappe kommt in aufbauenden PRs: 8a Dokumente und Fotos, 8b Vorbereitung in drei Teilen (Checklisten, Übungen, Einsatzkonzepte). Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0023](../adr/0023-dokumente-fotos.md) und [ADR 0024](../adr/0024-checklisten.md) und [ADR 0025](../adr/0025-planungen.md) und [ADR 0026](../adr/0026-uebungselemente.md) und [ADR 0027](../adr/0027-einsatzkonzepte.md).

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
| 10 | Checklisten | Modul `Checklisten`: Vorlagen mit Punkten (Haken, Zahl, Text), Einsatztypen, Zielgruppe (alle oder Spezialrollen), Zeitpunkt (Annehmen, Abfahrt, Ende), Reihenfolge (Recht `checks`); Seitenfenster «Checklisten» in der Lagekarte, Mängel mit Bemerkung und Einsatzrelevanz, Abschliessen; «Meine Checklisten» für Listen nach Einsatzende (30 Tage) | CL-01, CL-05; teilweise CL-02 bis CL-04, CL-06, CL-10, CL-11 | 8b umgesetzt (ohne Fahrzeuge) |
| 11 | Übungen | Modul `Planungen`: Verwaltung «Übungen» (Recht `ex_plan`) mit Titel, Aufgebotsmeldung, Einsatztyp mit «Planungen erlaubt», Übungsleitung, Aufgebot, Übungsplan (Beginn, Ende, Ort, Angaben) und Anmeldung; kopieren, nach dem Ende zurücksetzen; Karte «Übungsplan» in Übersicht und Einsätzen mit Anmeldung und Start durch die Übungsleitung; Übungsleitung leitet ohne Teilnahme und wird nicht alarmiert | UE-01, UE-04 bis UE-09; teilweise EI-33 | 8b umgesetzt |
| 11a | Übungselemente | Elemente je Planung: PLS (mit Zeitpunkt), Rettling, Sichtung, externe Einsatzkraft, Entfernen; Bezüge, Meldung, automatische Freigabe nach Minuten; Seitenfenster «Übung» und Vorschau auf der Karte der Übungsleitung | UE-02, UE-03 | 8b umgesetzt |
| 12 | Einsatzkonzepte | Modul `Konzepte`: Verwaltung «Einsatzkonzepte» (Recht `concepts`) mit Geltungsbereich (Bereich oder Abschnitt A–B mit Puffer, im Browser über das Gewässernetz berechnet), Elementen (Posten mit Auftrag und Zuteilung, Markierung, Bereich, Linie, Externe, Nachricht, Nachbieten), Verhalten je Konzept und Einsatztyp, «Aus Einsatz übernehmen»; Vorschlag oder automatisches Laden beim PLS, Fenster «Einsatzkonzepte» in der Lagekarte mit Vorschau, Auswahl, Auslösen offener Elemente und Entfernen; Anschlusskonzepte über das Suchgebiet | KZ-01, KZ-02, KZ-04 bis KZ-10; teilweise KZ-03, KZ-11 | 8b umgesetzt |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
- **Seiten als Text**: Seiten werden vorerst als Text mit Zeilenumbrüchen gezeigt; Markdown mit Bildern (DO-02) folgt.
- **Standorte und Einsätze** (DO-04): Die Zuordnung speichert der Server; Auswahl im Formular und Anzeige beim Standort folgen mit der Überarbeitung der Standorte.
- **Offline** (DO-08) und die **native App** (DO-13, FO-11) folgen mit der nativen Oberfläche; die API ist bereit.
- **Fotos ohne Verbindung** (FO-03): Der Server nimmt Fotos bis 24 Stunden nach der Aufnahme und bis zum Einsatzende an; die Warteschlange im Gerät folgt.
- **Blickrichtung**: Im Web aus dem GPS (`heading`), der Kompass kommt mit der nativen App.
- **Datenschutz, AAR und Lagebild** (DO-12, FO-06, FO-09, FO-10) mit Etappe 9, Demo mit Etappe 10.
- **Checklisten nur je Person**: Fahrzeuge fehlen im Neubau noch (FZ offen). Listen für Fahrzeugarten, periodische Kontrollen (CL-07), Mängelliste je Fahrzeug (CL-08) und «nicht einsatzbereit» (CL-09) folgen mit den Fahrzeugen.
- **Listen nach Einsatzende** stehen unter «Meine Checklisten» in der Übersicht, bis sie abgeschlossen sind, höchstens 30 Tage; Listen «beim Annehmen» und «vor der Abfahrt» nur, solange der Einsatz läuft.
- **Übungen**: Übungselemente wählen den Standort als Koordinaten (Kartenauswahl folgt). Aufzeichnung und öffentlicher Link (Etappe 10), Kalendereintrag, Replay (Etappe 9), feste Standorte je Planung (MB-04), gemeinsame Übungen (PO-10) und die native App folgen später. Antworten der Anmeldung werden beim Zurücksetzen und beim Ausschalten der Anmeldung gelöscht.
- **Mängel** bleiben beim Ausfüllen in der Liste; das Einsatzlog nennt Liste, Punkt und Bemerkung. AAR, Datenschutzauszug und Anonymisierung (CL-10) mit Etappe 9, native App und Demo (CL-11) später.

## Tests
- Einheitstests `Swiftwater.Dokumente.Tests`: Zugriff je Ordner, Suche, Lesebestätigung mit Fristen, Vorschläge, Dateitypen und Grössen, Bereinigen von JPEG, Freigaben mit Abrufgrenze.
- Integrationstests `DokumenteTests`: Ablage mit Hochladen, Suche und Bestätigung, Fotos im Einsatz, Freigabe für Externe mit Gastabruf.
- Architekturtest `Vertragstypen_haben_eindeutige_Namen`: OpenAPI kennt keine Namensräume, gleiche Namen in zwei Modulen überschreiben sich.
- Web: `dokumente.spec.ts` (Ordnerbaum, Teilbarkeit, Grössen, sichere Links, Gastadresse, Bildmasse, Base64).
- Einheitstests `Swiftwater.Checklisten.Tests`: Gültigkeit je Einsatztyp und Rolle, Werte je Art, Mängel, Abschliessen, Zugang nach Einsatzende und Ablauf nach 30 Tagen.
- Integrationstest `ChecklistenTests`: Vorlagen, 403 ohne Teilnahme, Ausfüllen mit Zahlenfehler, Mangel, Abschliessen, Einsatzlog, Deaktivieren beim Löschen, Listen nach Einsatzende unter `/meine/checklisten`.
- Web: `checklisten.spec.ts` (Rollen nach Kategorie, Anfrage, Fortschritt, Gruppen nach Einsatz).
- Einheitstests `Swiftwater.Planungen.Tests`: Prüfungen der Angaben, Übungsplan und Anmeldeschluss, Sperre, Kopie und Zurücksetzen, Start nur durch die Übungsleitung mit den Angemeldeten, Namen nur für die Übungsleitung.
- Integrationstest `PlanungenTests`: Auswahl, Typ ohne Planungen, 403 ohne Recht, Anmeldung und Absage, Start durch die Übungsleitung, Alarm nur der Angemeldeten, Leitung ohne Teilnahme, Sperre, Kopie, Zurücksetzen nach dem Ende.
- Web: `planungen.spec.ts` (Anfrage aus dem Formular, Entwurf, Farben).
- Einheitstests `Swiftwater.Konzepte.Tests`: Prüfung der Konzepte und Elemente, Geltungsbereich, Vorschlag und automatisches Laden mit offenen Elementen, Auslösen und Verwerfen, Entfernen, Anschluss.
- Integrationstest `KonzepteTests`: Konzept anlegen, Vorschlag nach dem PLS, Laden, Markierung mit Herkunft im Lagebild, Entfernen, Einsatzlog, Löschen.
- Web: `konzepte.spec.ts` (Koordinaten, Anfrage und Entwurf, Abschnitt A–B über das Gewässernetz, Geltungsbereich und Anschluss, Besetzung der Posten, Reihenfolge).

## Offen nach Etappe 8a und 8b
- DO-02 (Markdown), DO-04 (Anzeige), DO-06 (Fähigkeit, CSV), DO-08 (offline), DO-09 (je Einsatztyp, je Person), DO-11 (Funk-Gastseite), DO-12 (Etappe 9/10), DO-13 (native App), DO-14 (Ziehen, Mehrfach-Upload, Überprüfung fällig).
- FO-03 (Warteschlange), FO-04 (Blickkegel, Zähler), FO-05 (Blättern, Navigieren), FO-06, FO-09, FO-10 (Etappe 9), FO-11 (native App, Demo).
- Checklisten: Fahrzeuge (CL-02 bis CL-04, CL-07 bis CL-09), Hinweis im Menü (CL-06), AAR und Datenschutz (CL-10, Etappe 9), native App und Demo (CL-11).
- Übungen: Elemente aus der Karte wählen, Aufzeichnung, Kalender, Replay, MB-04, PO-10, native App und Demo.
- Einsatzkonzepte: Elemente Dokumente, Flusssperre, Funkkanäle, Helikopter und Aufzeichnung (KZ-03), native App und Demo-Modus (KZ-11).
