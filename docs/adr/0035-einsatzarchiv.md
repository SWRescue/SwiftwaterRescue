# ADR 0035: Einsatzarchiv

Status: vorgeschlagen (11.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Ein beendeter Einsatz soll sich als ZIP exportieren lassen, das ohne die App lesbar ist: für die Aufbewahrung, für Rechtsfälle und für die Übergabe an Behörden (LO-22, PHP `archive.php`). Quelle ist der aktuelle Stand oder die Sicherung vor dem Anonymisieren (LO-23, ADR 0032). Die Daten liegen in mehreren Modulen; Log, Nachrichten und Review kennt nur das Einsatzmodul.

## Entscheid
- **Ablauf im Organisationsmodul** (`EinsatzarchivHandler`): Dort liegen schon der Datenexport (`Exportpaket`, ADR 0030) und die Einsatzsicherung. Die Daten aller Module holt der Handler wie beim Datenexport über `IDatenexport` mit dem Umfang «Einsatz». Die Teile aus dem Einsatzmodul liefert der neue Contract `IEinsatzarchivquelle` (Organisation.Contracts), den das Einsatzmodul umsetzt (`Einsatzarchivquelle`). Die Abhängigkeit Einsatz → Organisation.Contracts bestand schon.
- **Verweise**: Zeilen anderer Tabellen, auf die der Einsatz mit ihrer Kennung (`Id`) verweist, kommen dazu (Personen, Einrückoptionen, Spezialrollen, Einsatztyp, Funkkanäle, Fahrzeuge). So lassen sich die Kennungen ohne die App auflösen.
- **Inhalt**:
  - `beschreibung.json` mit Einsatz, Typ, Meldung, Alarm, Ende, Stand, Quelle, anonym, App-Version und Grösse sowie SHA-256 jeder Datei;
  - `pruefsummen.sha256` im Format von `sha256sum`;
  - `daten/<Modul>/<Tabelle>.json|csv`;
  - `dokumente/` mit Einsatzlog und Nachrichten als PDF und CSV (Strichpunkt, UTF-8 mit BOM) und dem After Action Review als PDF;
  - `standorte/standorte.geojson` und `standorte.gpx` (eine Spur je Tabelle und Person, Rettling, Fahrzeug oder Luftfahrzeug, nach Zeit geordnet);
  - `dateien/` mit Binärdaten wie Sprachaufnahmen und Fotos.

  Geheimnisse fehlen wie beim Datenexport.
- **After Action Review**: Ohne «anonym» kommt das gesicherte PDF (`after-action-review-gesichert.pdf`), wenn es eines gibt, sonst das aktuelle Review mit allen Abschnitten. Mit «anonym» kommt das aktuelle Review mit Pseudonymen.
- **Anonym**:
  - Konten-Tabellen und Feedback-Antworten fallen weg.
  - Konto-Kennungen werden zu den Bezeichnungen des Einsatzes («Einsatzkraft n», sonst «Person n»), auch in Texten wie Empfängerlisten.
  - Namen in Texten werden ersetzt.
  - Beschreibungen, Bemerkungen, Notizen, Mitteilungen, E-Mail, Telefon und Anmeldename bleiben leer.
  - Dateien fehlen.

  Der aktuelle Stand eines anonymisierten Einsatzes ist immer anonym, die Sicherung auch mit Namen.
- **Routen** (Recht `archive`): `GET /verwaltung/einsaetze/{id}/archiv` (anonymisiert, Zeitpunkt der Sicherung) und `POST /verwaltung/einsaetze/{id}/archiv?quelle=aktuell|sicherung&anonym&sprache`. Laufende Einsätze ergeben `archiv.nicht_beendet` (409), eine fehlende Sicherung ergibt `archiv.keine_sicherung` (404). Die Einsatzstatistik ist auch mit diesem Recht erreichbar.
- **Protokoll**: «Einsatzarchiv exportiert (Quelle[, anonym])» im Applikationslog, ohne Inhalt.

## Folgen
- Bei der Quelle «Sicherung» stammen die Daten aus der Sicherung. Einsatzlog, Nachrichten und Review kommen aber aus dem aktuellen Stand, weil die Sicherung keine Dokumente enthält. Nach «Protokoll anonymisieren» sind sie deshalb auch in diesem Archiv anonym; die Tabellen der Sicherung enthalten den vollständigen Stand.
- Für die Verweise liest der Export die ganzen Tabellen der Organisation. Bei sehr grossen Organisationen dauert das Archiv deshalb länger, wie der Datenexport.
- Die AAR-Abschnitte Wasserzeiten, Checklisten und Mängel sowie Statusverlauf (PHP `wt`, `chk`, `st`) stehen nicht im Review-PDF. Die Daten selbst sind als Tabellen im Archiv.
