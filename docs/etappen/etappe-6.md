# Etappe 6: Sicherheit, Mittel und Umwelt

Ziel laut Konzept: **Einsatzkräfte geschützt, Messwerte und Helikopter auf der Karte**. Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0021](../adr/0021-sicherheit-umwelt-mittel.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Notruf (SOS) | Kartenknopf mit Halten und Countdown, kritischer Alarm an Einsatzkräfte in der Nähe, die Einsatzleitung oder alle; rote Leiste mit «Ich komme» und «Beenden»; Einsatzlog | SO-01 bis SO-04, SO-06 | umgesetzt |
| 2 | Wasserzeit | Start und Ende (auch für andere durch die Einsatzleitung), Kälteschutz je Person und als persönliche Vorgabe, Richtwert aus Tabelle je Kälteschutz und Wassertemperatur, Vorwarnung und Richtwert mit Alarm, automatische Erkennung am Gewässer, Ende bei Austritt und Einsatzende | WZT-01 bis WZT-04, WZT-06, WZT-07, WZT-09 bis WZT-11 | umgesetzt |
| 3 | Totmann | Überwachung nach Spezialrolle, Einrückoption oder Wasserzeit; Frage bei Stillstand, Meldung an die Einsatzleitung, automatischer Notruf, Standort verloren, Ende durch «OK», Bewegung oder «Kontakt hergestellt» | TM-01 bis TM-08 | umgesetzt |
| 4 | Pegel und Abfluss | Modul `Umwelt`: Messstationen des BAFU (Schnittstelle existenz.ch, Karte hydrodaten.admin.ch), Zwischenspeicher für alle Mandanten, Stationen um PLS und Einsatzorte, Werte bei Beginn und Ende ins Einsatzlog, persönliche Stationen, Seitenfenster und Kartenebene | PA-01 bis PA-08 | umgesetzt |
| 5 | Helikopter | Modul `Mittel`: ADS-B von adsb.fi und adsb.lol in Kreisen um die Einsatzorte, Filter mit Rettungskennungen, Sichtbarkeit, Ein/Aus je Einsatz und Einsatztyp, Spuren, Anzeige ohne Einsatz um feste Standorte | HE-01 bis HE-05 | umgesetzt |
| 6 | Verwaltung | «Sicherheit und Umwelt» (Recht `cfg_func` bzw. `cfg_map`) mit Stand der Quellen; persönliche Vorgaben in der Übersicht der Organisation | SO-06, WZT-02, TM-07, PA-04, PA-05, PA-07, HE-03 | umgesetzt |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
- **Prüfung beim Abfragen** statt Hintergrunddienst (ADR 0021).
- **Fahrzeuge** (FZ-01 bis FZ-15) brauchen BLE-Beacons in der nativen App und folgen mit deren Umstellung.
- **Unwetterwarnungen** (UW), **Kennlinien und Vorhersage** (PA-09 bis PA-17, PA-20) und die **Warnung bei steigendem Pegel** (PA-18, PA-19) bleiben offen; sie bauen auf den Messdaten dieser Etappe auf.

## Tests
- Einheitstests `Swiftwater.Sicherheit.Tests`: Richtwerte, Vorgaben, Notruf, Wasserzeit mit Vorwarnung und Automatik, Totmann.
- Einheitstests `Swiftwater.Umwelt.Tests`: Lesen der Quellen, nächste Stationen, festgehaltene Werte.
- Einheitstests `Swiftwater.Mittel.Tests`: Kreise der Relevanzzone, Rettungskennungen, Einstellungen, Lesen der ADS-B-Daten, Pause bei Ausfall.
- Integrationstests `SicherheitTests`: Notruf und Wasserzeit im Einsatz mit Einsatzlog, Einstellungen von Sicherheit, Umwelt und Helikoptern.
- Web: `sicherheit.spec.ts` (Uhr, Zahlenlisten, Messwerte, übersetzte Werte im Einsatzlog).

## Offen nach Etappe 6
- Fahrzeuge (FZ), Unwetterwarnungen (UW), Kennlinien, Vorhersage und Anstiegswarnung (PA-09 bis PA-20).
- Anzeige der Wasserzeit bei der Person auf der Karte und im Fenster «Einsatzkräfte» (WZT-05), Statistik (WZT-08), Replay (SO-05), Datenschutzauszug (TM-09) mit Etappe 9; Demo-Modus (SO-07) mit Etappe 10.
- Native Oberfläche für Notruf, Wasserzeit und Totmann.
