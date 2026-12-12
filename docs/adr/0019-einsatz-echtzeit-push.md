# ADR 0019: Einsatz-Kern, Echtzeit und Push

Status: vorgeschlagen (07.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 4 bringt das Modul `Einsaetze`: Alarm, Aufgebot, Annahme mit Einrückoption, Einsatzleitung, Nachrichten, Rettlinge, externe Einsatzkräfte und Einsatzlog, dazu Echtzeit (ADR 0007) und Push. Die PHP-Version fragt alle 4 s ab und schickt Push über Firebase (native App) bzw. Web-Push. Der Auftraggeber hat entschieden, das **bestehende Firebase-Projekt** weiter zu nutzen. Die Karte und alles, was davon abhängt, kommen mit Etappe 5.

## Entscheid
- **Daten je Mandant** (`EinsatzDbContext`, Schema `einsatz`): Einsätze, Teilnahmen, Nachrichten mit Lesestand, Rettlinge, Externe und Log. Typ, Farbe und Kategorie werden beim Start in den Einsatz kopiert, damit spätere Änderungen am Typ alte Einsätze nicht verändern.
- **Regeln aus der Einsatzkonfiguration** (ADR 0018) gelten über `IEinsatzkonfiguration`: Startrollen, aufbietbare Gruppen, Einzelpersonen, Bezug, Alarmstufen je Meldungstyp, Einrückoptionen und Spezialrollen je Kategorie, ausgeschaltete Funktionen. Jede Route einer Funktion prüft im Server, ob sie beim Typ eingeschaltet ist (`funktion.aus`).
- **Eine Teilnahme je Person**: Wer einen anderen Einsatz annimmt, muss `wechseln` bestätigen und verlässt den bisherigen (Log «wechsel»). Leitungsrechte gelten nur, solange die Person teilnimmt.
- **Abwesende** (Abwesenheiten, Aussetzen, Einsatzzeiten aus Etappe 2) werden nicht alarmiert, bleiben aber aufgeboten und können selbst annehmen.
- **Echtzeit mit SignalR** im Prozess der API (`/api/t/{mandant}/echtzeit`, ohne Azure SignalR Service, ADR 0013). Der Server schickt nur **Hinweise**: «einsatz» (ID, alle Mitglieder) und «meldung» (Alarm, Nachricht, Ende, Test, nur an die betroffenen Konten). Der Client lädt danach über die API nach, wo die Rechte geprüft werden. So kommen nie Daten an Personen, die sie nicht sehen dürfen. Die Mitgliedschaft wird beim Verbinden geprüft. Ohne Verbindung fragen die Seiten alle 15 s ab.
- **Push über Firebase Cloud Messaging (HTTP v1)** für Web und App. Der Server signiert den OAuth-Token selbst mit dem Dienstkonto (keine zusätzliche Bibliothek). Der Versand läuft über eine Warteschlange im Hintergrund (`FirebaseVersand`), damit kein Use Case auf Firebase wartet. Ungültige Tokens werden entfernt. Ohne Dienstkonto ist Push aus, Echtzeit und Abfrage laufen weiter.
- **Push-Geräte sind mandantenübergreifend** (`PushGeraet`, Schema `push`): ein Gerät, ein Token, ein Konto. Meldet sich eine andere Person auf dem Gerät an, geht der Token an sie über. Das Abmelden im Web meldet das Gerät ab.
- **Web**: Firebase-SDK nur beim Einschalten nachgeladen; der Service Worker `sw.js` erhält die öffentliche Konfiguration über die Adresse (Etappe 11j: derselbe Service Worker hält auch den Offline-Zwischenspeicher, PW-01 bis PW-05). Die offene App zeigt jede Meldung als Banner mit Ton (EI-41), auch bei Stufe «Keine».
- **Personen entfernen**: Deaktivieren trägt die Person aus laufenden Einsätzen aus (`IPersonDeaktiviert`), Löschen auch ihre Push-Geräte. In beendeten Einsätzen bleiben Teilnahme und Log bestehen.

## Folgen
- Die Firebase-Konfiguration steht in `Push:Firebase` (öffentliche Web-Konfiguration und VAPID-Schlüssel in den Einstellungen, Dienstkonto als Datei oder geheime Einstellung, nie im Repository; [BETRIEB.md](../BETRIEB.md#push-und-echtzeit)).
- Mehrere Instanzen der API brauchen später einen SignalR-Backplane (Azure SignalR Service oder Redis); die Module kennen nur `IMeldungen`.
- Kritische Töne auf iOS (Critical Alerts), Vollbild-Alarm und Hintergrund-Standort kommen mit der nativen App ab Etappe 5.
- Funktionen mit Karte (Standort zentrieren und folgen, Darstellung der Externen, Fundorte, Status und Eintreffzeit) folgen mit Etappe 5.

## Verworfene Alternativen
- **Daten über SignalR senden** (ADR 0007 sah Änderungsmeldungen mit Daten vor): Die Rechte müssten im Hub ein zweites Mal geprüft werden, je Empfänger anders. Mit Hinweisen und Nachladen genügt eine Prüfung. Bei grossen Einsätzen lässt sich das später gezielt ändern.
- **Firebase Admin SDK**: zusätzliche Abhängigkeit für zwei HTTP-Aufrufe.
- **Web-Push direkt mit VAPID** statt über Firebase: zweiter Versandweg neben der App, ohne Vorteil, da das Firebase-Projekt besteht.
- **Push im Request senden**: Ein langsamer oder ausgefallener Firebase-Dienst würde den Alarm verzögern.
