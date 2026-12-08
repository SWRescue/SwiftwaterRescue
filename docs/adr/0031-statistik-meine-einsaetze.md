# ADR 0031: Statistik und «Meine Einsätze»

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Die Verwaltung braucht Kennzahlen je Einsatztyp und je Person (LO-02, LO-05). Jede Einsatzkraft soll die eigene Statistik sowie Log und Replay ihrer beendeten Einsätze sehen (LO-04, LO-06). Die Organisation entscheidet, ob und wie anonym das geschieht und welche Knöpfe erscheinen (LO-12). Die PHP-Version rechnete die Einsatzzeit aus Annahme und Austritt; ein Wiedereintritt überschrieb dort die Annahmezeit.

## Entscheid
- **Berechnung im Modul Einsaetze** (`Statistik` in `Auswertung.cs`) aus beendeten Einsätzen, Teilnahmen, Spuren und Rettlingen; keine eigene Statistiktabelle. Die Rechnung läuft im Speicher je Abfrage.
- **Einsatzzeit** wird in der Teilnahme summiert (`Sekunden`, `ErstAngenommen`), damit Austritt und Wiedereintritt richtig zählen. Für ältere Teilnahmen gilt Austritt minus Annahme.
- **Reaktionszeit**: erste Annahme minus Alarmzeit, nur bei Einsätzen, nie negativ. **Strecke zu Fuss**: Summe der Abstände der Spurpunkte (Haversine), Sprünge über 55 m/s fallen weg.
- **Filter** `von`, `bis` (Alarmzeit), `typ[]`, `art` (alle, einsatz, uebung) und `einsatz`; Monate in Europe/Zurich. Der Typfilter der Verwaltung wird im Browser gemerkt.
- **Einsicht** je Organisation in `Einsichtseinstellungen`: `aus`, `anonym` (Standard) oder `vollstaendig`, dazu die Knöpfe `log`, `replay`, `aar`, `aar_word`, `aar_pdf`. Die AAR-Knöpfe wirken, sobald der AAR besteht (9f).
- **Anonym** werden Log und Replay nachträglich umgeschrieben (`Pseudonyme`): andere Personen heissen «Einsatzkraft n», Rettlinge «Rettling n», ihre IDs werden leer; Namen in Texten werden ersetzt (längste zuerst). Die eigenen Angaben bleiben.
- **Routen**:
  - `GET /verwaltung/statistik/einsaetze`, `GET /verwaltung/statistik/personen` mit dem Recht `stats`.
  - `GET`/`PUT /verwaltung/einsicht` mit dem Recht `cfg_my`.
  - `GET /meine/einsaetze`, `/meine/einsaetze/statistik`, `/meine/einsaetze/{id}/log`, `/meine/einsaetze/{id}/replay` für Mitglieder. Ist die Einsicht aus, antworten Log und Replay mit 403 `einsicht.aus`; fremde oder laufende Einsätze mit 404.
- **Export** der Statistik pro Person als CSV im Browser (Strichpunkt, BOM, ohne Formeln).

## Folgen
- Fahrten (EK-05) und «Suchgebiet erreicht» (EK-06) werden noch nicht erfasst; die Kennzahlen dazu folgen mit diesen Funktionen.
- Bei sehr vielen Einsätzen mit langen Spuren wird die Abfrage langsam; dann lohnt sich eine vorberechnete Strecke je Teilnahme beim Einsatzende.
- Das Umschreiben der Texte ersetzt nur bekannte Namen; frei eingegebene Hinweise auf Personen (z. B. Spitznamen) bleiben stehen.
