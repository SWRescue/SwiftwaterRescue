# ADR 0020: Lage, Geodaten und Start der Flutter-Umstellung

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 5 bringt die Karte: Markierungen, Bereiche und Linien, PLS, Fliessgeschwindigkeit, Suchgebiet entlang des Gewässers, Flusssperren, ETA, abgesuchte Strecken, Flussdistanz, feste Standorte mit Kategorien, Eigenschaften und Abgleich mit OpenStreetMap, dazu die Geodaten-Quellen (eigene PostGIS-Datenbank, PostGIS-API, Overpass). In der PHP-Version rechnet der Browser Suchgebiet, ETA und Flussdistanz aus dem Gewässernetz (`common.js`); der Server liefert nur das Gewässernetz mit Cache. Ausserdem beginnt die Umstellung der Flutter-App.

## Entscheid
- **Zwei Module**: `Geodaten` (Plattform, ohne Mandant: Quellen, Cache des Gewässernetzes je Kachel, Objekte am Gewässer, Statistik) und `Lage` (je Mandant, Schema `lage`: Lage eines Einsatzes, Markierungen, PLS, Flusssperren, Raster der abgesuchten Strecken, feste Standorte mit Kategorien, Eigenschaften und Navigationspunkten, Einstellungen von Karte und Funktionen).
- **Berechnung im Client**: Suchgebiet, ETA, Flussdistanz und Abdeckung rechnet die Oberfläche aus dem Gewässernetz (`features/lage/geo.ts`, übertragen aus `common.js`, mit Tests). So bleiben Ergebnisse gleich wie in der PHP-Version, der Server trägt keine Rechenlast, und die native App kann dieselben Regeln übernehmen. Der Server speichert nur, was alle sehen müssen (PLS, Fliessgeschwindigkeit, Sperren, Raster).
- **Abgesuchte Strecken** zählt der Server: Jede Standortmeldung (ohne manuelle und ungenaue) markiert ihre Rasterzelle; von Hand markierte Abschnitte überschreiben das Raster. Die Oberfläche verbindet Raster und Gewässernetz zu Abschnitten von 50 m.
- **Geodaten-Quellen in der Plattform**: Reihenfolge, Ein/Aus, Overpass-Server und Haltedauer des Caches stellt die Plattformadministration ein. Verbindung zu PostGIS (`ConnectionStrings:PostGis`) und Schlüssel der PostGIS-API stehen nur in der Konfiguration bzw. im Key Vault, nie in der Datenbank oder der Oberfläche (ADR 0015).
- **Schutz vor SSRF**: Overpass-Server und PostGIS-API sind absolute `http(s)`-Adressen; der HTTP-Handler der Geodaten (`Netzschutz`) prüft beim Verbinden die aufgelöste Adresse und lehnt interne Netze ab (Ausnahme nur mit `Geodaten:InterneAdressenErlaubt` für Tests und eigene Server im lokalen Netz); Tabellennamen werden geprüft.
- **Abfrage vom Gerät als Rückfall**: Antwortet keine Quelle des Servers, fragt die Oberfläche Overpass direkt ab und meldet das Ergebnis (`gewaessernetz/ergebnisse`) für die Statistik und den Cache.
- **Aktualisierung**: Die Lage folgt den Echtzeit-Hinweisen «einsatz» (ADR 0019); Positionen fragt die offene Karte zusätzlich alle 15 s ab.
- **Flutter-App ins neue Repo**: `mobile/` ist übernommen und baut weiter gegen die alte API. Die Datenschicht für die neue API (`lib/neu/`: Anmeldung mit Zwei-Faktor, Erneuern, Organisationen, Einsatzliste) steht parallel und wird schrittweise angeschlossen. Die Pipeline `mobile.yml` prüft und baut Android und iOS **ohne Signatur**; Schlüssel kommen später nur als Secrets dazu.

## Folgen
- Offen nach Etappe 5 (siehe [PARITAET.md](../PARITAET.md)): Drehen der Karte, Anzeige der Koordinaten im gewählten System, Navigation mit 🧭, Karte ohne Einsatz, eigene PMTiles-Karte, Vorbereitungsansicht «Geodaten übernehmen», täglicher Abgleich der festen Standorte mit OpenStreetMap und die native Oberfläche auf der neuen API.
- Ändert sich eine Regel der Berechnung, muss sie in Web und App gleich nachgeführt werden; die Tests in `geo.spec.ts` beschreiben das Verhalten.
- Statistik und Cache gelten für die ganze Plattform; Abfragen eines Mandanten füllen den Cache für alle.

## Verworfene Alternativen
- **Berechnung im Server**: einheitlich für alle Clients, aber jede Änderung der Fliessgeschwindigkeit oder des PLS bräuchte eine neue Berechnung und Übertragung von Flächen; die Karte wäre ohne Verbindung blind.
- **Geodaten je Mandant**: doppelter Cache und doppelte Abfragen bei Overpass für dieselben Gewässer, ohne Nutzen, weil OpenStreetMap-Daten öffentlich sind.
- **Flutter-App neu beginnen**: verlöre die erprobten Teile (Alarme, Hintergrund-Standort, Beacons); die Oberfläche wird stattdessen schrittweise auf die neue API umgestellt.
