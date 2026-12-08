# Etappe 9: Auswertung und Datenschutz

Ziel laut Konzept: **Statistik, Replay, AAR, Archiv, Anonymisierung, Auszüge**. Die Etappe kommt in aufbauenden PRs: 9a Aufzeichnung und Replay, 9b Impressum, Lizenzen und Datenschutz, danach Datenschutzauszüge, Statistik und AAR, Archiv und Anonymisierung. Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0028](../adr/0028-aufzeichnung-replay.md) und [ADR 0029](../adr/0029-rechtliches.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Aufzeichnung | Wahl beim Start mit Vorauswahl je Einsatztyp, auch bei Systemstart und Planungsstart; Start, Pause, Fortsetzen und Beenden durch die Einsatzleitung mit Einsatzlog; Hinweis in Lagekarte und Einsatzkarte; Spuren der Einsatzkräfte, Rettlinge und Helikopter | AR-01 bis AR-03 | 9a umgesetzt |
| 2 | Replay | Verwaltung «Aufzeichnungen» (Recht `stats`): Liste, Replay mit Karte, Zeitregler mit Balken der Zeiträume, Abspielen 1–120× (Leertaste), Spurlänge, Ansicht und Grösse, automatischer Ausschnitt, Personen nach Spezialrolle mit Folgen, Markierungen, Nachrichten, PLS und Einsatzlog mit Sprung zum Zeitpunkt | AR-04 | 9a umgesetzt |
| 3 | Löschen | Aufzeichnung je Einsatz löschen (Recht `purge`), Log und übrige Daten bleiben | AR-05 | 9a umgesetzt |
| 4 | Rechtliches | Seite «Impressum, Lizenzen & Datenschutz» ohne Anmeldung (`/rechtliches`, mit Organisation `/rechtliches/{mandant}`), Verwendungseinschränkungen, Bibliotheken, eingeschaltete Daten und Dienste der Module, Datenschutzerklärung; Verwaltung «Rechtliches» (Recht `legal`) mit Logo; Logo in der Kopfzeile der Verwaltung | RC-01 bis RC-06 | 9b umgesetzt (RC-04 ohne Anonymisierungsfristen, RC-06 ohne native App und öffentliche Ansicht) |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
- **Ohne Suchgebiet**: Das Replay zeigt den PLS, nicht das Suchgebiet (siehe ADR 0028).
- **Helikopter** werden aufgezeichnet, solange eine Lagekarte des Einsatzes offen ist.
- **Löschen** verlangt das Recht `purge` statt der Administration.
- **Native App**: Steuerung und Hinweis folgen mit der nativen Einsatzoberfläche.
- **Seite ohne Organisation**: `/rechtliches` bei der Anmeldung zeigt nur die allgemeinen Teile, weil die Organisation noch nicht feststeht.
- **Logo** wird bei den rechtlichen Angaben gespeichert (PNG, JPEG, WebP bis 300 KB) und später vom AAR mitbenutzt.

## Tests
- Einheitstests `AufzeichnungTests` (Einsaetze): Zustandswechsel, Aufzeichnung beim Start, Abschnitte, Spurpunkte nur bei laufender Aufzeichnung, Löschen.
- `MittelTests`: Helikopterposition wird an die Aufzeichnung gemeldet.
- Integrationstests `AufzeichnungTests`: Start, Pause, Fortsetzen, Standort, Beenden, Replay, Löschen; ohne Anmeldung 401.
- Web: `replay.spec.ts` (Zeiträume, Interpolation, Lücken, Spuren, Sichtbarkeit), `aufzeichnungen.spec.ts` (Liste, Löschen mit zwei Klicks).
- `RechtlichesTests` (Organisation): Trimmen und leere Werte, Logo-Prüfung, Längen; Integrationstest Einstellen mit Recht `legal`, Lesen ohne Anmeldung, 403 ohne Recht.
- Web: `rechtliches.spec.ts` (Gruppierung der Quellen, sichere Links, Logo-Prüfung, Seite mit und ohne Organisation).
