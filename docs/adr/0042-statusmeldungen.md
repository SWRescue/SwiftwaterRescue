# ADR 0042: Statusmeldungen und Eintreffzeit

Status: vorgeschlagen (12.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Die PHP-Version zeigt je Einsatzkraft einen Status (unterwegs, vor Ort, im Wasser …), ein Ziel und die Eintreffzeit. Der Status wechselt anhand des Standorts von selbst (ST-01 bis ST-13). Etappe 11c überträgt das auf den Neubau.

## Entscheid
- **Einstellungen im Modul Einsatzkonfiguration**: `Statusvorgaben` liegen als JSON-Spalte in den Einsatzeinstellungen der Organisation. Sie enthalten die Statusliste, Umwegfaktor, Rückfallgeschwindigkeit, Routingdienst, Radien je Einsatztyp und Ziele je Einrückoption (Schlüssel = Code der Option). Ein leerer Wert gilt als Vorgabe; damit braucht die Migration keine Datenkopie. `Pruefen` filtert Unbekanntes still heraus, etwa Ziele unbekannter Optionen oder automatische Status in der Liste der ausgeblendeten. Ungültige Namen, Farben, Bereiche und Routingdienste weist es mit stabilen Codes zurück.
- **Systemstatus mit festen Codes** (`travel`, `base`, `site`, `task`, `water`, `pause`, `relieved`, `nopos`, `lost`): Die Automatik arbeitet nur mit diesen. Sie lassen sich umbenennen und umfärben, aber nicht löschen. Eigene Status bekommen einen Code `c_…`.
- **Zustand an der Teilnahme**: Status, Ziel (Art, Id, zuletzt aufgelöste Lage, Name, Folgeziel), geglättete Geschwindigkeit, Eintreffzeit mit Quelle und Stand des letzten Routings liegen als Spalten an `Teilnahme` (Modul Einsaetze). Ältere Teilnahmen werden beim ersten Bedarf initialisiert (`SicherstellenAsync`).
- **Automatik im Server** bei jeder Standortmeldung, damit Web, native App und Hintergrundstandort gleich wirken. Das Ziel wird bei jeder Meldung neu aufgelöst: PLS und Markierung über `ILagestand`, Posten über die Konzeptmarkierung mit passender Auftragsrolle (sonst der PLS), fester Standort über die Id oder den nächsten. Ein Punkt bleibt fest.
- **Eintreffzeit**: Luftlinie × Umwegfaktor ÷ geglättete Geschwindigkeit (exponentiell 0.6/0.4, höchstens 70 m/s). Unter 1 m/s gilt die Rückfallgeschwindigkeit (Quelle «schaetzung», sonst «luftlinie»). Mit Routingdienst fragt der Server höchstens jede Minute oder nach 500 m Bewegung OSRM oder Valhalla an (Timeout 8 s, Netzschutz gegen interne Adressen). Ohne Antwort gilt die Luftlinie.
- **Wasserzeit gekoppelt** über Contracts: `IStatusEmpfaenger` (Sicherheit) reagiert auf «Im Wasser», `ITeilnahmestatus` (Einsaetze) setzt den Status nach Start und Ende der Wasserzeit. Die Module kennen sich nur über diese Schnittstellen.
- **Sichtbarkeit**: «Ziel unbekannt» sieht nur die Einsatzleitung; alle anderen sehen «Unterwegs».

## Folgen
- Start- und Zielpunkt gehen an den eingestellten Routingdienst. Das ist ein externer Dienst, den die Organisation selbst wählt; die Datenschutzerklärung der Organisation muss ihn nennen.
- Replay, AAR-Abschnitt «Statusverlauf» und Statistik je Status (ST-11) bauen auf den Logeinträgen «status» auf und folgen mit dem Teil «Auswertung» von Etappe 11.
- Die native App übernimmt «Mein Status», «Zum Ziel» und die Anzeige auf der Karte mit dem Teil «Native App».
