# ADR 0022: Kommunikation (Funk, E-Mail-Alarm, Erreichbarkeit)

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 7 bringt die Kommunikation: Funk mit Durchsagen und Live-Konferenz je Kanal, Links für externe Gäste, den Start von Einsätzen aus E-Mails sowie die Erreichbarkeit der nativen Apps mit stillem Test und Probealarm. Die PHP-Version erledigt fällige Aufgaben (Postfach abrufen, stiller Test, Probealarm) bei Anfragen offener Apps und über einen Cron-Job des Hostings; Konferenzen laufen über einen eigenen LiveKit-Server.

## Entscheid
- **Ein Modul `Kommunikation`** (Schema `kommunikation`) mit Funk (Kanäle, Einstellungen je Einsatztyp, Durchsagen, Gastlinks, Stummschaltungen), E-Mail-Alarm (Postfach, Regeln je Einsatztyp, Eingänge) und Erreichbarkeit (Gerätezustand, Einstellungen, Stand der Fälligkeiten). Es spricht mit `Einsaetze` und `Einsatzkonfiguration` nur über deren Contracts.
- **Aufnahmen getrennt**: Die Audiodaten liegen in einer eigenen Tabelle, damit Listen und Einsatzzustand sie nie mitladen. Die Aufbewahrung je Einsatztyp (Aufnahme und Transkript, nur Transkript, nur Aufnahme, nichts) wirkt beim Einsatzende.
- **Hochladen als Rohdaten**: Durchsagen kommen als Rohinhalt mit dem Audioformat als Content-Type (WebM, Ogg, MP4/AAC, MPEG, WAV). Die Route nimmt auch `*/*` an, damit falsche Typen in der Prüfung als `funk.format` enden und nicht beim Routing. Die Web-App sammelt Aufnahmen ohne Verbindung und sendet sie alle 10 s erneut (FK-06).
- **Konferenz über LiveKit**: Die API stellt nur kurzlebige Zugangstoken aus (HS256 mit Schlüssel und Geheimnis der Organisation); Sprechrecht, Stummschaltung durch die Einsatzleitung und Kanalrechte stehen im Token. Die Web-App lädt `livekit-client` erst beim Beitritt.
- **Gäste** bekommen einen zufälligen Link je Einsatz und Kanal (nur der Hash wird gespeichert). Sie sehen keine Namen der Einsatzkräfte; der Link endet mit dem Einsatz. Links für Externe sind je Einsatztyp ausgeschaltet, bis die Verwaltung sie freigibt.
- **Fälligkeiten ohne Hintergrunddienst**: Offene Apps und Seiten rufen `POST /faelligkeiten` etwa jede Minute auf; zusätzlich gibt es `POST /faelligkeiten/cron` mit dem geheimen Schlüssel des E-Mail-Alarms für einen Cron-Job. Gleichzeitige Aufrufe lösen jede Aufgabe nur einmal aus (Sperre je Organisation im Prozess und gespeicherter Stand mit Zeitpunkt des letzten Laufs).
- **E-Mail-Alarm**: IMAP über MailKit oder Webhook mit der rohen E-Mail (Schlüssel im Kopf `X-Swiftwater-Schluessel` oder als `?schluessel=`). Absender und Bestätigung (SPF, DKIM oder DMARC im obersten `Authentication-Results`) werden je Einsatztyp geprüft. Koordinaten (LV95, LV03, WGS84, auch in Kartenlinks) werden optional zum PLS.
- **Geheimnisse** (Postfach-Passwort, LiveKit-Geheimnis, Schlüssel der Transkription) liegen mit ASP.NET Data Protection verschlüsselt in der Datenbank und kommen nie zurück an die Oberfläche (nur «gesetzt»). Webhook-Schlüssel und Gasttoken werden nur als Hash gespeichert.
- **Netzschutz**: Einstellbare Adressen (Postfach, Medienserver, Transkription) werden nur auf öffentlichen IP-Adressen erreicht; `Kommunikation:InterneAdressenErlaubt` hebt das für Entwicklung und Tests auf.
- **Transkripte** stehen nicht im Einsatzlog, sondern bei der Durchsage; das Log nennt Kanal und Dauer.
- **Erreichbarkeit je Organisation**: Der Gerätezustand wird je Mandant gespeichert (keine Verbindung zwischen Organisationen, siehe Grundsätze). Ampel und Gründe berechnet der Server.

## Folgen
- Ohne LiveKit-Server gibt es nur Durchsagen; ohne Transkriptionsdienst keine Transkripte.
- Ohne offene App und ohne Cron-Job werden Postfach, stiller Test und Probealarm erst beim nächsten Aufruf ausgeführt.
- Offen nach Etappe 7 (siehe [PARITAET.md](../PARITAET.md)): Funk und Gerätemeldung in der nativen App (FK-12, ER-01), Sprechtasten auf der Karte (FK-13, FK-16, FK-18), automatisches Abspielen beim Mithören (FK-05), Replay und anonymisierte Ansicht (Etappe 9), Datenauskunft und Löschung des Gerätezustands (ER-08, Etappe 9), stiller Test der Partner (ER-10, Etappe 10).

## Verworfene Alternativen
- **Hintergrunddienst für Postfach und Tests**: auf jedem Hosting nötig und bei mehreren Instanzen doppelt; die Aufrufe offener Apps und der Cron-Job reichen.
- **Audio als Base64 in JSON**: ein Drittel grösser und unnötig im Arbeitsspeicher; Rohdaten mit Content-Type sind einfacher.
- **Eigener WebRTC-Server im Prozess der API**: zu aufwendig und skaliert schlecht; LiveKit ist frei und lässt sich selbst betreiben.
