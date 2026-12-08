# Etappe 5: Lage und Geodaten, Start Flutter-Umstellung

Ziel laut Konzept: **Einsatz mit Karte im Web und in der App**. Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0020](../adr/0020-lage-geodaten.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Modul `Geodaten` | Quellen PostGIS, PostGIS-API und Overpass in einstellbarer Reihenfolge, Cache je Kachel mit Sperre und abgelaufenen Daten als Rückfall, Statistik je Quelle und Herkunft, Objekte am Gewässer, Schutz vor internen Adressen | SG-10 bis SG-16, KA-16 | umgesetzt |
| 2 | Modul `Lage` | Lage je Einsatz (Schema `lage`): PLS des Einsatzes und je Rettling, Fliessgeschwindigkeit, Markierungen, Bereiche und Linien mit Symbol, Flusssperren, Raster der abgesuchten Strecken | SG-01 bis SG-04, SG-18, SG-20, SG-22, MB-01, MB-12, MB-13 | umgesetzt |
| 3 | Feste Standorte | Punkte, Bereiche und Linien mit Kategorien, Eigenschaften (Wirkung), Navigationspunkten und Reihenfolge; Übernahme von Objekten am Gewässer, Abgleich mit OpenStreetMap auf Knopfdruck | MB-03, MB-07 bis MB-09, MB-11, MB-14, MB-17 | umgesetzt (täglicher Abgleich offen) |
| 4 | Lagekarte im Web | Vollbildkarte mit Leaflet, Menü und Seitenfenstern; Suchgebiet entlang des Gewässers mit allen Armen, Posten und Sperren, Kreis als Rückfall; ETA; abgesuchte Strecken mit Verblassen und Markieren; Flussdistanz mit Vergleichsgeschwindigkeiten; Geodaten-Ebene | KA-01, KA-02, KA-13, SG-05 bis SG-09, SG-17, SG-19, SG-21, SG-23, WZ-01 | umgesetzt |
| 5 | Verwaltung | «Feste Standorte» (Recht `cfg_map` bzw. `geo`), «Lage» mit Kartenanbietern (je Einsatztyp), Koordinatensystem, Symbolen, Funktionen und Objektarten; Plattform → «Geodaten-Quellen» | KA-15, SG-11, SG-12, SG-24 | umgesetzt |
| 6 | Flutter | App ins Repository übernommen, Pipeline ohne Signatur für Android und iOS, Datenschicht für die neue API (Anmeldung, Zwei-Faktor, Organisationen, Einsatzliste) | NT-01, NT-07 (Teil) | begonnen |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
- **Berechnung im Client** wie in der PHP-Version (ADR 0020); der Server speichert nur gemeinsame Daten.
- **Geodaten-Quellen gelten für die ganze Plattform**; Verbindungsangaben und Schlüssel nur in der Konfiguration ([BETRIEB.md](../BETRIEB.md#geodaten)).
- **Flutter**: Auf Wunsch des Auftraggebers kommt `mobile/` ins neue Repository. Die App spricht vorerst die alte API; die Oberfläche wird in den nächsten Etappen auf `lib/neu` umgestellt.

## Tests
- Einheitstests `Swiftwater.Geodaten.Tests`: Quellen in Reihenfolge mit Rückfall, Cache und Sperre, Statistik, Aufbereitung der Objekte am Gewässer.
- Einheitstests `Swiftwater.Lage.Tests`: Regeln der Domäne (PLS, Markierungen, Sperren, Raster, feste Standorte, Abgleich) und Handler.
- Integrationstests `LageTests`: Lagebild, Rechte, ausgeschaltete Funktionen, feste Standorte und Einstellungen.
- Web: Specs für Suchgebiet, ETA, Flussdistanz und Abdeckung (`geo.spec.ts`), Quellen und Sperren (`quellen.spec.ts`), Verwaltung der festen Standorte (`standorte.spec.ts`).
- Flutter: `flutter analyze` und `flutter test`, darunter `neu_api_test.dart` für die neue Datenschicht.

## Offen nach Etappe 5
- Drehen der Karte und Kompass (KA-04), Anzeige der Koordinaten im gewählten System (WZ-03), Navigation mit 🧭 (WZ-02, MB-15), Karte ohne Einsatz (MB-05, KA-10), eigene PMTiles-Karte (KA-14), Flusssperren in der Flussdistanz (WZ-04).
- Vorbereitungsansicht «Geodaten übernehmen» (MB-16) und täglicher Abgleich (MB-17).
- Funktionen mit Karte aus Etappe 4 (Personeninfo, Folgen, Status, Eintreffzeit) und Messstationen, Helikopter (Etappe 6).
- Native Oberfläche auf der neuen API, Signatur, TestFlight und Google Play (NT-01 bis NT-20).
- Datenschutzauszug und Bereinigung des Rasters (SG-25) mit Etappe 9.
