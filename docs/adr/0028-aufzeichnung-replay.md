# ADR 0028: Aufzeichnung und Replay

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Einsätze und Übungen sollen sich nachträglich abspielen lassen (AR-01 bis AR-05). Die Aufzeichnung wird beim Start gewählt, mit einer Vorauswahl je Einsatztyp. Die Einsatzleitung startet, pausiert, setzt fort und beendet sie jederzeit. Aufgezeichnet werden die Standortmeldungen der Einsatzkräfte, die Standorte der Rettlinge und die Helikopter. Das Replay in der Verwaltung zeigt dazu Markierungen, Nachrichten, PLS und Einsatzlog im zeitlichen Verlauf.

## Entscheid
- **Zustand und Spuren im Modul `Einsaetze`**:
  - Der Einsatz erhält `Aufzeichnung` (Aus, Laeuft, Pausiert) und `Aufgezeichnet`.
  - Die Tabelle `Aufzeichnungsabschnitte` hält die Zeiträume (Von, Bis).
  - Die Tabelle `Spurpunkte` hält Art (Person, Rettling, Helikopter), Bezug, Name, Zeit und Position.

  Standortmeldungen und Fundorte entstehen ohnehin in diesem Modul. Ein eigenes Modul bräuchte für jede Meldung einen zusätzlichen Aufruf über Contracts.
- **Helikopter über den Contract `IAufzeichnungsspur`**: Das Modul `Mittel` meldet die Positionen bei jeder Abfrage der Lagekarte, wie die übrigen automatischen Abläufe (ADR 0021). Gespeichert wird je Flugzeug höchstens alle 10 Sekunden. Ein eigener Hintergrunddienst ist nicht nötig, solange eine Lagekarte offen ist.
- **Replay als eine Abfrage** (`GET /verwaltung/aufzeichnungen/{id}`). Markierungen mit Lebensdauer (gesetzt, entfernt) und PLS liefert `Lage` über den Contract `ILageverlauf`. Spuren gehen als `[Sekunden ab Beginn, Breite, Länge]` an den Browser, nach Zeit sortiert. Der Browser interpoliert zwischen zwei Meldungen, aber nicht über Lücken von mehr als 120 Sekunden und nicht über Pausen.
- **Rechte**: Liste und Replay mit dem Recht `stats` (alle Einsätze auswerten), ohne Teilnahme. Löschen mit `purge`; die PHP-Version verlangte die Administration. Löschen entfernt nur Spuren und Zeiträume, Einsatzlog und übrige Daten bleiben (AR-05).
- **Anzeigeeinstellungen nur im Browser** (Spurlänge, Ansicht, Grösse) in `localStorage`, wie in der PHP-Version.

## Folgen
- Neue Abhängigkeiten `Einsaetze.Application` → `Lage.Contracts` und `Mittel.Application` → `Einsaetze.Contracts`.
- Das Suchgebiet wird im Replay nicht gezeichnet. Es hängt von Gewässernetz, Fliessgeschwindigkeit und Sperren zum jeweiligen Zeitpunkt ab, und Sperren werden nicht verlaufsgenau gespeichert.
- Helikopter werden nur aufgezeichnet, solange jemand die Lagekarte offen hat.
- Die native App erhält die Steuerung der Aufzeichnung mit ihrer Einsatzoberfläche, das Replay bleibt im Web.

## Verworfene Alternativen
- **Eigenes Modul `Auswertung` mit Ereignissen aus allen Modulen**: Bräuchte einen Ereignisbus für jede Standortmeldung, ohne fachlichen Gewinn.
- **Spuren aus dem letzten Standort der Teilnahme rekonstruieren**: Der Verlauf geht dabei verloren, gespeichert wird nur der letzte Standort.
- **Replay seitenweise laden**: Ein Einsatz hat höchstens einige zehntausend Punkte, eine Abfrage genügt und hält den Zeitregler flüssig.
