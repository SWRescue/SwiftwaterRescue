# Etappe 4: Einsatz-Kern

Ziel laut Konzept: **Einsatz von Alarm bis Ende im Web**. Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0019](../adr/0019-einsatz-echtzeit-push.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Modul `Einsaetze` | Domäne, Anwendung, Persistenz je Mandant (Schema `einsatz`), Migration, Endpunkte unter `/api/t/{mandant}` | Grundlage | umgesetzt |
| 2 | Alarm und Aufgebot | Start mit Typ, Meldung, Alarmzeit (bis 24 h zurück) und Bezug; Gruppen, Einzelpersonen (filterbar) oder «Alle»; Startrecht über Startrollen; Abwesende werden nicht alarmiert; Nachbieten | EI-01, EI-02, EI-14, EI-15, EI-18, EI-19, EI-21, EI-23, EI-38 | umgesetzt |
| 3 | Teilnahme | Annehmen mit Einrückoption der Kategorie, Wechsel zwischen Einsätzen mit Bestätigung, Austreten und Wiedereintritt, Sichtbarkeit und Beitritt für alle, parallele Einsätze | EI-04, EI-05, EI-07, EI-17, EI-34, EI-36 | umgesetzt |
| 4 | Einsatzleitung | Leitung über Spezialrolle, Einrückoption, Recht oder Start (nur mit Teilnahme); Spezialrollen setzen, Personen entfernen, Beitritt erlauben, beenden | EI-09, EI-10, EI-11 | umgesetzt |
| 5 | Kategorien | Primär-, Sekundäreinsatz (ohne Alarm und Push) und freies Ereignis; Stufen je Meldungstyp | EI-26, EI-27, EI-29, EI-30, EI-32 | umgesetzt |
| 6 | Nachrichten | an Teilnehmende, Empfänger markieren, Senderecht je Rolle, Lesen für alle, Zähler Ungelesenes, Standort der sendenden Person | NA-01 bis NA-04 | umgesetzt (Kartenmarkierung mit Etappe 5) |
| 7 | Rettlinge und Externe | Rettlinge erfassen, gerettet, entfernen; Externe aus Vorlage oder frei | RE-01, RE-02, EX-01, EX-02, EX-04 | umgesetzt ohne Karte |
| 8 | Einsatzlog | Start, Annahme, Wechsel, Austritt, Rollen, Entfernen, Nachbieten, Beitritt, Rettlinge, Externe, Ende | Grundlage für Etappe 9 | umgesetzt |
| 9 | Echtzeit | SignalR-Hub je Mandant mit Hinweisen «einsatz» und «meldung», Rückfall auf Abfrage alle 15 s | ADR 0007, ADR 0019 | umgesetzt |
| 10 | Push | Firebase Cloud Messaging für Web und App, Geräte je Konto, Versand im Hintergrund, Web-Push mit Service Worker, Testalarm | EI-03, EI-41, EI-42 | umgesetzt (nativ mit Etappe 5) |
| 11 | Personen entfernen | Deaktivieren trägt aus laufenden Einsätzen aus, Löschen entfernt Push-Geräte | BE-06 | umgesetzt |
| 12 | Web | Seite «Einsätze» (Liste, Start, Benachrichtigungen, Testalarm), Einsatzansicht ohne Karte, Alarm-Banner mit Ton, Standort teilen | | umgesetzt |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
Die Frage zum Umfang von Etappe 4 blieb offen; umgesetzt ist dieser Vorschlag:
- **Alles mit Karte kommt mit Etappe 5**: Zentrieren und Folgen, «Mein Standort», eigener Punkt, Personeninfo, Darstellung der Externen, Fundort, Knopfzeile der Rettlinge, Lage anderer Einsätze, Fahrten und «Suchgebiet erreicht» (EK-03 bis EK-09, EX-03, RE-04, EI-37) sowie Statusmeldungen und Eintreffzeit (ST-01 bis ST-13). Der Standort wird in Etappe 4 nur gespeichert.
- **Push über Firebase für Web und App**: In den Einstellungen stehen nur die öffentliche Web-Konfiguration und der VAPID-Schlüssel, das Dienstkonto liegt ausserhalb des Repositorys. Ohne Dienstkonto ist Push aus.
- **Planungen** (EI-31, EI-33) kommen mit den vorbereiteten Übungen (Etappe 8).

## Tests
- Einheitstests `Swiftwater.Einsaetze.Tests`: Regeln der Domäne (Start und Alarmzeit, Nachbieten, beendeter Einsatz, Austreten und Wiedereintritt, Standort, Nachrichten und Lesestand, Rettlinge, Externe, Push-Geräte).
- Integrationstests `EinsatzTests`: Ablauf von Start bis Ende mit Sichtbarkeit, Annahme, Leitung, Rollen, Beitritt und Log; nur eine Teilnahme; Nachrichten, Rettlinge, Externe und Standort; Deaktivieren trägt aus; ausgeschaltete Funktion wird abgelehnt; Testalarm und Push ohne Firebase.
- Web: Spec für das Neuladen bei Echtzeit-Hinweisen und die Abfrage ohne Verbindung.

## Offen nach Etappe 4
- Karte und alles, was davon abhängt (siehe oben), native App mit Vollbild-Alarm, kritischen Tönen und Hintergrund-Standort: Etappe 5.
- Testalarm nach 30 s mit Abbrechen im Profil (EI-42) und Annehmen direkt aus dem Alarm-Banner (EI-41): mit der Einsatz-App in Etappe 5.
- Einsätze im Kalender, Planungen und Prüfung auf Übungsdaten beim Löschen (BE-07): Etappe 8.
- Backplane für SignalR bei mehreren Instanzen der API.
