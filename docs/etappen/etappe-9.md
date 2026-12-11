# Etappe 9: Auswertung und Datenschutz

Ziel laut Konzept: **Statistik, Replay, AAR, Archiv, Anonymisierung, Auszüge**. Die Etappe kommt in aufbauenden PRs: 9a Aufzeichnung und Replay, 9b Impressum, Lizenzen und Datenschutz, 9c Datenschutzauszug und Datenexport, 9d Statistik und «Meine Einsätze», 9e Anonymisierung, 9f After Action Review, 9g Einsatzfeedback und AAR-Arbeitsplatz, 9h Einsatzarchiv, danach 9i Lagebild, Einsatzlog und die übrigen AAR-Abschnitte. Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0028](../adr/0028-aufzeichnung-replay.md), [ADR 0029](../adr/0029-rechtliches.md), [ADR 0030](../adr/0030-datenschutzauszug-export.md), [ADR 0031](../adr/0031-statistik-meine-einsaetze.md) [ADR 0032](../adr/0032-anonymisierung.md), [ADR 0033](../adr/0033-after-action-review.md) [ADR 0034](../adr/0034-einsatzfeedback.md), [ADR 0035](../adr/0035-einsatzarchiv.md) und [ADR 0036](../adr/0036-lagebild-einsatzlog.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Aufzeichnung | Wahl beim Start mit Vorauswahl je Einsatztyp, auch bei Systemstart und Planungsstart; Start, Pause, Fortsetzen und Beenden durch die Einsatzleitung mit Einsatzlog; Hinweis in Lagekarte und Einsatzkarte; Spuren der Einsatzkräfte, Rettlinge und Helikopter | AR-01 bis AR-03 | 9a umgesetzt |
| 2 | Replay | Verwaltung «Aufzeichnungen» (Recht `stats`): Liste, Replay mit Karte, Zeitregler mit Balken der Zeiträume, Abspielen 1–120× (Leertaste), Spurlänge, Ansicht und Grösse, automatischer Ausschnitt, Personen nach Spezialrolle mit Folgen, Markierungen, Nachrichten, PLS und Einsatzlog mit Sprung zum Zeitpunkt | AR-04 | 9a umgesetzt |
| 3 | Löschen | Aufzeichnung je Einsatz löschen (Recht `purge`), Log und übrige Daten bleiben | AR-05 | 9a umgesetzt |
| 4 | Rechtliches | Seite «Impressum, Lizenzen & Datenschutz» ohne Anmeldung (`/rechtliches`, mit Organisation `/rechtliches/{mandant}`), Verwendungseinschränkungen, Bibliotheken, eingeschaltete Daten und Dienste der Module, Datenschutzerklärung; Verwaltung «Rechtliches» (Recht `legal`) mit Logo; Logo in der Kopfzeile der Verwaltung | RC-01 bis RC-06 | 9b umgesetzt (RC-04 ohne Anonymisierungsfristen, RC-06 ohne native App und öffentliche Ansicht) |
| 5 | Auszug und Export | Verwaltung «Datenschutz»: Datenschutzauszug je Person als PDF oder ZIP (JSON, CSV, Standorte als GeoJSON, Profilbild, eigene Aufnahmen; Recht `dsar`), Datenexport der Organisation als ZIP mit optionalen Dateien oder Übersicht als PDF (Recht `dsar_org`), ohne Passwörter, Schlüssel und Token; Verlauf mit höchstens 200 Einträgen und Applikationslog | RC-07 bis RC-09 | 9c umgesetzt (AAR im Export folgt mit dem AAR) |
| 6 | Statistik und Meine Einsätze | Verwaltung «Statistik» (Recht `stats`): Einsätze je Typ mit gemerktem Typfilter, Personen mit Einsatzzeit, Reaktionszeit, Strecke zu Fuss, Einrückoptionen, Monatsbalken und CSV; «Meine Einsätze» für alle Mitglieder mit eigener Statistik, Log und Replay; Verwaltung «Einsicht» (Recht `cfg_my`): aus, anonym oder vollständig und sichtbare Knöpfe | LO-02, LO-04 bis LO-06, LO-12 | 9d umgesetzt (LO-05/06 ohne Fahrten und Suchgebiet erreicht) |
| 7 | Anonymisierung | Verwaltung «Anonymisierung» (Recht `anon`): Stufen Anzeige, Sprachaufnahmen, Replay, Protokoll, Freitexte, Teilnahmen, Fotos und Aufzeichnung, angeboten ja/nein, Fristen je Einsatztyp für Einsätze und Übungen mit Vorgaben, Sicherung je Typ; Einsätze filtern und mehrere oder einzeln anonymisieren, Anzeige aufheben; automatischer Lauf ohne Cron; Pseudonyme ohne Zuordnungstabelle in allen Modulen; Sicherung vor der ersten endgültigen Stufe; Fristen in der Datenschutzerklärung; «Meine Einsätze» ohne Stufen | LO-03, LO-07 bis LO-10, LO-16, LO-23, RC-04 | 9e umgesetzt |
| 8 | After Action Review | Verwaltung «After Action Review einrichten» (Recht `aar_cfg`): Titel, Organisation, Logo, Felder (Zwischentitel, Text, mehrzeilig, Datum, Uhrzeit, Zahl, Auswahl, Ja/Nein, Bilder), Abschnitte aus dem Einsatz und erlaubte Dokumente je Zustand; Review je beendetem Einsatz aus der Statistik (Rechte `aar`, `aar_rel`) mit Bildern, Freigabe und «nicht relevant»; Word und PDF auf dem Server in vier Sprachen, auf Wunsch anonym; «Meine Einsätze» mit Ansicht, Word und PDF; Sicherung als PDF vor der Anonymisierung (Recht `aar_arch`), Sperre danach | LO-11, LO-13 bis LO-15 | 9f umgesetzt, Abschnitte Wasserzeiten und Checklisten in 9i (Statusverlauf folgt mit ST) |
| 9 | Einsatzfeedback und AAR-Arbeitsplatz | Einrichtung beim Review: ein/aus, Einleitung, Frist, ohne Namen, automatisch je Einsatztyp, eigene Fragen; Anfordern, Erinnern und Abschliessen mit Benachrichtigung; Antworten unter «Meine Einsätze»; Abschnitt im Dokument; Arbeitsplatz mit Seitenfenster Feedback (Stand, Auszählung, Antworten) und Einsatzlog mit Suche; Anonymisierung der Antworten | LO-17 bis LO-20 | 9g umgesetzt (LO-17 ohne Hinweis in der Einsatz-App) |
| 10 | Einsatzarchiv | Aus der Statistik je beendetem Einsatz (Recht `archive`): ZIP mit Daten aller Module (JSON, CSV) und den Stammdaten der Verweise, Einsatzlog und Nachrichten (PDF, CSV), After Action Review (gesichert oder aktuell), Standortverläufe (GeoJSON, GPX), Dateien, Beschreibung und SHA-256-Prüfsummen; Quelle aktueller Stand oder Sicherung vor dem Anonymisieren, wahlweise anonym; Applikationslog | LO-22 | 9h umgesetzt |
| 11 | Lagebild und Einsatzlog | Lagebild als PDF für die Einsatzleitung (Funktion `sitrep`) im Menü der Lagekarte: Skizze mit Suchgebiet, Markierungen, Kräften, Rettlingen und PLS, Lage, Rettlinge, Kräfte je Spezialrolle, Externe, Aufträge, Markierungen, letzte 20 Log-Einträge, wahlweise anonym und auf die Kartenansicht beschränkt; Nachrichten im Volltext im Einsatzlog; Gross-Modus des Logs; AAR-Abschnitte Wasserzeiten sowie Checklisten und Mängel | LO-01, LO-21, LO-13, WZT-08, CL-10 | 9i umgesetzt (ohne native App, Link zur öffentlichen Ansicht, Fahrten und Statusverlauf) |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
- **Ohne Suchgebiet**: Das Replay zeigt den PLS, nicht das Suchgebiet (siehe ADR 0028).
- **Helikopter** werden aufgezeichnet, solange eine Lagekarte des Einsatzes offen ist.
- **Löschen** verlangt das Recht `purge` statt der Administration.
- **Native App**: Steuerung und Hinweis folgen mit der nativen Einsatzoberfläche.
- **Seite ohne Organisation**: `/rechtliches` bei der Anmeldung zeigt nur die allgemeinen Teile, weil die Organisation noch nicht feststeht.
- **Auszug ohne Tabellenliste**: Zeilen gehören zur Person, wenn das Konto darin vorkommt oder sie auf eine solche Zeile verweisen (ADR 0030).
- **PDF auf Deutsch** mit technischen Tabellen- und Spaltennamen.
- **Sicherung** des Einsatzes ist ein ZIP wie der Datenexport, eingeschränkt auf den Einsatz; zugänglich wird sie mit dem Einsatzarchiv (9f).
- **Automatischer Lauf** höchstens alle 10 Minuten je Organisation und 20 Stufen je Lauf (ADR 0032).
- **Logo** wird bei den rechtlichen Angaben gespeichert (PNG, JPEG, WebP bis 300 KB); das AAR hat wie im PHP-System ein eigenes Logo in seiner Einrichtung.
- **AAR-Dokumente** entstehen auf dem Server statt im Browser und werden je Zustand auch dort erlaubt oder verweigert (ADR 0033).
- **Einsatzfeedback**: Erinnern ergänzt neue Teilnehmende und öffnet eine geschlossene Anfrage wieder; offene Anfragen stehen unter «Meine Einsätze» auch bei ausgeschalteter Einsicht (ADR 0034).

- **Einsatzzeit** wird je Teilnahme summiert (`Sekunden`), weil ein Wiedereintritt die Annahmezeit überschreibt; ältere Teilnahmen rechnen mit Austritt minus Annahme.
- **Reaktionszeit** = erste Annahme minus Alarmzeit, nur bei Einsätzen (nicht bei Übungen).
- **Strecke zu Fuss** aus den aufgezeichneten Spuren; Sprünge über 55 m/s zählen nicht.
- **Monate** in Schweizer Ortszeit, ohne Lücken.
- **Anonym** heisst: andere Personen als «Einsatzkraft n», Rettlinge als «Rettling n», eigene Angaben bleiben; Standardeinstellung ist anonym mit allen Knöpfen.

## Tests
- Einheitstests `AufzeichnungTests` (Einsaetze): Zustandswechsel, Aufzeichnung beim Start, Abschnitte, Spurpunkte nur bei laufender Aufzeichnung, Löschen.
- `MittelTests`: Helikopterposition wird an die Aufzeichnung gemeldet.
- Integrationstests `AufzeichnungTests`: Start, Pause, Fortsetzen, Standort, Beenden, Replay, Löschen; ohne Anmeldung 401.
- Web: `replay.spec.ts` (Zeiträume, Interpolation, Lücken, Spuren, Sichtbarkeit), `aufzeichnungen.spec.ts` (Liste, Löschen mit zwei Klicks).
- `RechtlichesTests` (Organisation): Trimmen und leere Werte, Logo-Prüfung, Längen; Integrationstest Einstellen mit Recht `legal`, Lesen ohne Anmeldung, 403 ohne Recht.
- Web: `rechtliches.spec.ts` (Gruppierung der Quellen, sichere Links, Logo-Prüfung, Seite mit und ohne Organisation).
- `ExportpaketTests` (Organisation): CSV, GeoJSON, ZIP, Dateinamen; Integrationstest Auszug (ZIP, PDF mit Umlauten), Export, Verlauf, keine Geheimnisse, 403 ohne Rechte, 404 für fremde Personen.
- Web: `datenschutz-verwaltung.spec.ts` (Dateiname, Personenwahl, Rechte, Export über POST).
- `AuswertungTests` (Einsaetze): Filter, Reaktionszeit, Wege mit Sprüngen, Monate in Ortszeit, Einsatzzeit über Wiedereintritt, Standard der Einsicht, Pseudonyme; Integrationstest Statistik mit Recht, Meine Einsätze anonym, Einsicht aus (403), 404 für fremde Einsätze.
- Web: `statistik-werte.spec.ts` (Zeitraum, Formate, CSV ohne Formeln, Knöpfe), `meine-einsaetze.spec.ts` (Liste, Knöpfe, Log, Einsicht aus).
