# ADR 0021: Sicherheit, Umwelt und Mittel

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 6 bringt die Funktionen zum Schutz der Einsatzkräfte: Notruf (SOS), Wasserzeit mit Richtwerten je Kälteschutz und Wassertemperatur, Totmann-Überwachung. Dazu kommen Messdaten des BAFU (Pegel, Abfluss, Wassertemperatur) und Helikopter aus offenen ADS-B-Daten. In der PHP-Version prüft der Server Totmann und Wasserzeit bei jeder Abfrage des Einsatzzustands (Polling alle 4 s); Messdaten und ADS-B holt der Server und hält sie zwischen.

## Entscheid
- **Drei Module**: `Sicherheit` (Schema `sicherheit`: Notrufe, Wasserzeiten, Totmann-Meldungen, Einstellungen, persönlicher Kälteschutz), `Umwelt` (Schema `umwelt`: Einstellungen, persönliche Stationen, festgehaltene Werte je Einsatz; die Messdaten selbst gelten für alle Mandanten und liegen nur im Zwischenspeicher) und `Mittel` (Schema `mittel`: Helikopter-Einstellungen und Ein/Aus je Einsatz). Sie sprechen mit `Einsaetze` und `Lage` nur über deren Contracts (`IEinsatzZugriff`, `IEinsatzorte`).
- **Prüfung beim Abfragen**: Wie in der PHP-Version prüft der Server Totmann, Vorwarnung und Richtwert der Wasserzeit sowie die automatische Wasserzeit beim Abfragen des Sicherheitsstands (alle 10 s, solange die Karte offen ist) und bei jeder Standortmeldung. Ein Hintergrunddienst entfällt; damit läuft es auch dort, wo kein Dauerprozess erlaubt ist. Mehrfachmeldungen verhindert der gespeicherte Zustand je Wasserzeit bzw. Meldung.
- **Alarme** gehen über `IEinsatzZugriff.MeldenAsync` (Push und Echtzeit-Hinweis aus Etappe 4) mit der Stufe aus den Einstellungen; der Notruf ist immer «Kritisch».
- **Einheitliche Schlüssel**: Kälteschutz `none`, `wet`, `dry`; Empfänger des Notrufs `nahe`, `leitung`, `alle` (PHP: `near`, `lead`, `all`; das Migrationswerkzeug muss sie bei der Übernahme der Einstellungen abbilden).
- **Messdaten** zuerst über die Schnittstelle api.existenz.ch, Gefahrenstufe und Einordnung von der Karte auf hydrodaten.admin.ch; beide in der Konfiguration abschaltbar ([BETRIEB.md](../BETRIEB.md#umwelt)). Werte bei Beginn (sobald ein PLS bekannt ist) und Ende des Einsatzes kommen ins Einsatzlog.
- **Helikopter** über adsb.fi und adsb.lol (gratis, ohne Schlüssel). Abgefragt wird nur in Kreisen um PLS, Rettlinge, Markierungen und Einsatzkräfte (höchstens 6 Kreise), mit Zwischenspeicher je Kreis und 20 s Pause, wenn alle Quellen ausfallen. Ohne Einsatz: Umkreis um die festen Standorte (HE-05). Positionen werden nicht gespeichert; Spuren liegen nur im Arbeitsspeicher.
- **Rechte**: Notruf, Wasserzeit und Totmann mit dem Recht «Funktionen einstellen» (`cfg_func`), Helikopter mit «Karte einstellen» (`cfg_map`).

## Folgen
- Offen nach Etappe 6 (siehe [PARITAET.md](../PARITAET.md)): Fahrzeuge mit BLE-Beacons (braucht die native App), Unwetterwarnungen, Kennlinien und Vorhersage der Fliessgeschwindigkeit, Warnung bei steigendem Pegel, Demo-Modus, Replay und Statistik der Wasserzeit.
- Ist niemand mit offener Karte im Einsatz und meldet kein Gerät einen Standort, wird der Totmann erst bei der nächsten Abfrage geprüft. Die native App meldet Standorte im Hintergrund und löst die Prüfung so aus.

## Verworfene Alternativen
- **Hintergrunddienst für Totmann und Wasserzeit**: genauer im Takt, aber nicht auf jedem Hosting möglich und bei mehreren Instanzen doppelt; die Abfragen kommen ohnehin regelmässig.
- **OpenSky als ADS-B-Quelle**: verlangt für brauchbare Abfragen ein Konto; nach den Grundsätzen nur Quellen ohne Schlüssel.
