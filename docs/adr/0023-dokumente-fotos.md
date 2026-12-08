# ADR 0023: Dokumente und Fotos

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 8a bringt die Dokumentenablage der Organisation (Ordner mit Zugriff, Versionen, Suche, Lesebestätigung, Vorschläge, Links für Externe) und Fotos mit Standort im Einsatz. Dateien können gross sein, kommen von Mitgliedern und werden an Externe ohne Anmeldung ausgeliefert. Fotos enthalten EXIF-Daten (Gerät, Ort, Zeit), die nicht weitergegeben werden sollen.

## Entscheid
- **Ein Modul `Dokumente`** (Schema `dokumente`) mit Ablage, Vorschlägen, Freigaben für Externe und Fotos. Es spricht mit `Einsaetze`, `Organisation` und `Kommunikation` (Push) nur über deren Contracts.
- **Inhalte getrennt**: Dateiinhalte und Bilder liegen in eigenen Tabellen, damit Listen sie nie mitladen; der Speicher je Organisation und je Einsatz wird beim Hochladen geprüft.
- **Hochladen als Rohdaten** mit Content-Type und Metadaten in der Adresse. Die Grenze `MaxRequestBodySize` wird je Anfrage auf die eingestellte Dateigrösse gesetzt (höchstens 100 MB); Kestrel, IIS und Reverse Proxy müssen das zulassen (siehe [BETRIEB.md](../BETRIEB.md)).
- **Dateityp nach Inhalt**: Endung und erste Bytes müssen zum erlaubten Typ passen; frei ergänzte Endungen werden nur als Download ausgeliefert.
- **Auslieferung**: Dateien kommen mit `Content-Security-Policy: sandbox`, `nosniff` und als `attachment`; nur PDF und Bilder dürfen `inline` angezeigt werden. So kann eine hochgeladene HTML- oder SVG-Datei kein Skript im Namen der App ausführen.
- **Volltext mit PdfPig** (Apache 2.0, ohne native Abhängigkeiten): Text je Seite beim Hochladen, gespeichert für die Suche mit Fundstelle.
- **Fotos werden auf dem Gerät verkleinert** (Kantenlänge und Qualität aus der Verwaltung) und mit Vorschau gesendet. Der Server prüft JPEG und entfernt die Metadatenblöcke (APP1–APP15, Kommentare) direkt im Datenstrom, ohne Bildbibliothek. Standort, Genauigkeit und Richtung kommen als eigene Felder und lassen sich beim Aufnehmen abwählen.
- **Lesebestätigung** mit Fristen: Erinnerungen laufen über `IFaelligkeit` (aus ADR 0022) ohne Hintergrunddienst.
- **Links für Externe**: zufälliges Token, gespeichert wird nur der Hash; der Link gehört zu einem Einsatz und endet mit ihm oder mit der Rücknahme. Abrufe je Stunde sind begrenzt; Ansehen oder Herunterladen wählt die Einsatzleitung, Vorgaben macht die Verwaltung. Nur Dokumente in teilbaren Ordnern.
- **Eindeutige Namen der Contracts**: OpenAPI kennt keine Namensräume; zwei gleich benannte Typen in verschiedenen Modulen überschreiben sich im Schema. Ein Architekturtest verhindert das (Anlass: `VerschiebenAnfrage` in Lage und Dokumente, Letzteres heisst jetzt `EinordnenAnfrage`).

## Folgen
- Grosse Dateien belasten die Datenbank; ein späterer Wechsel auf einen Dateispeicher (Blob Storage) bleibt hinter der Schnittstelle des Speichers möglich.
- Gescannte PDF ohne Textebene sind nicht durchsuchbar (keine Texterkennung).
- Offen nach Etappe 8a siehe [etappe-8.md](../etappen/etappe-8.md) und [PARITAET.md](../PARITAET.md).

## Verworfene Alternativen
- **Bildbibliothek im Server** (ImageSharp, SkiaSharp): Lizenz bzw. native Abhängigkeiten; das Verkleinern auf dem Gerät spart zudem Datenvolumen im Einsatz.
- **Multipart-Formulare**: mehr Aufwand beim Puffern und Prüfen; Rohdaten mit Content-Type genügen für eine Datei je Anfrage.
- **Dateien im Dateisystem des Servers**: auf mehreren Instanzen und bei der Sicherung schwieriger; vorerst Datenbank.
- **Öffentliche Links ohne Einsatzbezug**: schwer zu überblicken und zurückzunehmen; Links leben nur mit dem Einsatz.
