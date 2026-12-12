# Verwaltung

Die Bereiche der Verwaltung stehen links in der Organisation, gegliedert nach Kategorien (Personen, Einsatz, Funktionen, Karte & Daten, Auswertung, Übungen, Rechtliches, Dokumente, Konnektivität, System). Ein Klick auf eine Kategorie klappt sie auf oder zu; das Gerät merkt sich, welche offen sind. Das Suchfeld darüber findet einen Bereich nach Namen, Enter öffnet den ersten Treffer. Am Handy steht statt der Navigation eine Auswahlliste. Jeder Bereich braucht ein eigenes Recht; wer es nicht hat, sieht den Bereich nicht. Geprüft wird immer im Server.

Hinweise wie «Gespeichert.» verschwinden nach wenigen Sekunden von selbst; Fehler bleiben stehen. Vor dem Entfernen fragt der Knopf nach («Wirklich entfernen?»).

Alle Bereiche sind gleich aufgebaut:

- **Leiste oben**: Titel, «+ Neu …» und bei längeren Listen ein Suchfeld.
- **Deaktiviert (N)**: Deaktivierte Einträge (z. B. Einsatzgruppen, Einrückoptionen, Spezialrollen, Vorlagen für Externe, Fahrzeugarten, feste Standorte) stehen getrennt in einer zugeklappten Gruppe. Das Gerät merkt sich, welche Gruppen aufgeklappt sind.
- **Ungespeicherte Änderungen**: Sobald ein Formular geändert ist, zeigt eine gelbe Leiste «Ungespeicherte Änderungen». Wer den Bereich wechselt, wird gefragt, ob die Änderungen verworfen werden sollen; beim Schliessen der Seite fragt der Browser.
- **Zahlenfelder** zeigen darunter den erlaubten Bereich (und, wo festgelegt, Einheit und Standard).
- **Ladefehler** erscheinen als Meldung mit «Erneut versuchen».

**Endgültig löschen** ist ein Spezialrecht und keiner Standardrolle zugeteilt. Zusammen mit dem Recht des Bereichs löscht es auch, was sonst nur deaktiviert wird: Personen, die sich schon angemeldet haben oder in Einsatz- oder Übungsdaten vorkommen, beendete Einsätze, Fähigkeiten mit Einträgen, Fahrzeugarten samt ihren Fahrzeugen und Mängeln sowie deaktivierte Einrückoptionen und Spezialrollen. Vorher fragt ein Dialog mit den Folgen nach; das Löschen lässt sich nicht rückgängig machen und steht im Applikationslog. Bisherige Einsätze zeigen gelöschte Personen als «Gelöschte Person», gelöschte Einrückoptionen und Spezialrollen behalten dort ihren Namen.

## Personen {#mitglieder}

Personen aufnehmen (neues Konto mit vorläufigem Passwort oder Einladung eines bestehenden Kontos), Rollen und Gruppen zuweisen, deaktivieren oder entfernen. Entfernen lassen sich ohne Spezialrecht nur eingeladene oder nie angemeldete Personen, die in keinem Einsatz und keiner Übung vorkommen; alle anderen werden deaktiviert. Passwort und Zwei-Faktor-Anmeldung lassen sich zurücksetzen. Rollen vergeben kann nur, wer selbst mindestens diese Rechte hat.

## Benutzerrollen {#rollen}

Eine Benutzerrolle ist eine Sammlung von Rechten. Die Rolle Systemadministrator hat alle Rechte und ist fest. Vorausgewählte Rollen erhalten neue Personen automatisch.

## Anmeldung & Passwort {#richtlinie}

Passwortregeln (Länge, Zeichenarten) und die Pflicht zur Zwei-Faktor-Anmeldung für die Organisation.

## Einsatzgruppen {#gruppen}

Gruppen mit Farbe, z. B. Boot, Strömungsretter, Pikett. Sie dienen dem Aufgebot und der Anzeige auf der Karte.

## Abwesenheiten {#abwesenheiten}

Abwesenheiten aller Personen ansehen und erfassen.

## Ausbildung {#ausbildung}

Fähigkeiten und Kurse mit Gültigkeit (z. B. 12 Monate), Pflicht für alle oder einzelne Gruppen, Stand je Person und Export als CSV.

## Einstellungen {#einstellungen}

Name, Logo, Vorgabesprache, Einheit der Geschwindigkeit und weitere Vorgaben der Organisation.

## Einsatztypen {#einsatztypen}

Einsatztypen sind frei konfigurierbar. Je Typ lassen sich Funktionen ein- und ausschalten (Suchgebiet, Funk, Wasserzeit, Fotos, öffentliche Ansicht …), Standardaufgebot, Meldung und ob er für Übungen und Planungen erlaubt ist.

## Einrücken und Rollen {#einsatzkraefte}

Spezialrollen im Einsatz (Boot, Schwimmer, Sicherung …) und Einstellungen zum Einrücken. Deaktivierte Einrückoptionen und Spezialrollen lassen sich mit «Endgültig löschen» entfernen.

## Vorlagen für Externe {#vorlagen-externe}

Vorlagen für externe Einsatzkräfte wie Polizei, Feuerwehr oder Helikopter, mit Symbol und Farbe.

## Status {#status}

Statusmeldungen und Eintreffzeit der Einsatzkräfte. Die Funktion «Statusmeldungen» schaltest du unter «Funktionen» je Einsatztyp ein.

- **Statusliste**: Name, Farbe, Reihenfolge und ob der Status als verfügbar zählt. Die Systemstatus (Unterwegs, Am Stützpunkt, Vor Ort, Im Auftrag, Im Wasser, Pause, Abgelöst, Kein Standort, Ziel unbekannt) lassen sich umbenennen, aber nicht löschen; eigene Status kommen dazu.
- **Eintreffzeit**: Luftlinie mal Umwegfaktor geteilt durch die gemessene Geschwindigkeit; steht die Person, gilt die eingestellte Geschwindigkeit. Mit einem Routingdienst (OSRM oder Valhalla) rechnet der Server die Fahrzeit über die Strasse; «Verbindung testen» zeigt Antwortzeit, Fahrzeit und Strecke.
- **Je Einsatztyp**: Radien um PLS, Posten, feste Standorte und Markierungen, ab denen jemand «Vor Ort» ist, die Warnung «Ziel unbekannt» und ausgeblendete Status.
- **Ziel je Einrückoption**: PLS, Posten, fester Standort (ein bestimmter oder der nächste) oder kein Ziel, das Folgeziel nach dem Stützpunkt und der Status beim Einrücken.

## Direktanruf {#direktanruf}

Telefonnummern der Teilnehmenden im Einsatz, mit Knopf «Anrufen». Zusätzlich muss die Funktion «Direktanruf» beim Einsatztyp eingeschaltet sein.

- **Telefonnummern im Einsatz anzeigen**: Hauptschalter; ohne ihn sieht niemand Nummern.
- **Knopf «Anrufen»**: öffnet die Telefon-App mit der Nummer.
- **Jede Person pflegt ihre Nummer selbst**: sonst trägt nur die Personenverwaltung die Nummer ein (unter «Personen» → Bearbeiten).
- **Nur für die Einsatzleitung**: sonst sehen alle Teilnehmenden die Nummern.

Nummern sieht nur, wer am Einsatz teilnimmt; die öffentliche Ansicht, das Replay und der Demo-Modus zeigen keine.

## Funktionen {#funktionen}

Welche Funktionen der App für die Organisation grundsätzlich zur Verfügung stehen.

## Feste Standorte {#standorte}

Standorte wie Bootshaus, Materialdepot oder Einwasserstellen, die in jedem Einsatz auf der Karte erscheinen. Kategorien mit «Priorisiert» stehen im Fenster «Markierungen» zuoberst.

## Fahrzeuge {#fahrzeuge}

Fahrzeuge mit einem Bluetooth-Beacon (iBeacon) erscheinen im Einsatz auf der Karte, sobald ein Gerät der Teilnehmenden sie sieht.

**Fahrzeuge**: Name, Art, Kürzel, Farbe, Beschreibung und Beacon (UUID, Major, Minor; UUID leer = Standard-UUID der Organisation). «Verladen auf» legt fest, auf welchem Fahrzeug es ohne Einsatz steht oder hängt; «Standort» setzt den Standort ohne Einsatz von Hand, etwa das Depot.

**Arten**: Name, Symbol, ob die Art Personen aufnimmt und ob sie ein Wasserfahrzeug ist. Unter «Kann aufnehmen» stehen die Arten, die dieses Fahrzeug tragen oder ziehen kann, mit der Höchstzahl je Art und insgesamt. Arten mit Fahrzeugen lassen sich nur deaktivieren; mit dem Recht «Endgültig löschen» nach einer Rückfrage samt ihren Fahrzeugen löschen.

**Einstellungen**: wer Fahrzeuge im und ohne Einsatz sieht (ohne Einsatz auch nur Personen mit dem Recht «Fahrzeuge sehen»), nach wie vielen Minuten ohne Sichtung der Marker blass wird, Meldeabstände, ob Geräte auch ausserhalb von Einsätzen melden dürfen, ob das Verladen automatisch erkannt wird (gleicher Ort, gleiche Bewegung) und ob Personen ab einer Signalstärke als «an Bord» gelten.

Auf der Lagekarte steht je Verbund ein Marker an der Spitze, etwa das Zugfahrzeug mit Anhänger und Boot. Das Popup zeigt Art, letzte Sichtung, Batterie, Mängel, Personen an Bord und die geladenen Fahrzeuge; Teilnehmende und die Einsatzleitung verladen und laden dort von Hand ab. Verladen, Abladen und die erste Sichtung stehen im Einsatzlog, die Spur im Replay.

## Mängel {#maengel}

Mängelliste je Fahrzeug: Mangel erfassen (einsatzrelevant ja/nein), bearbeiten, beheben mit Bemerkung, wieder öffnen oder löschen. «Als nicht einsatzbereit melden» kennzeichnet ein Fahrzeug mit Grund. Einsatzrelevante offene Mängel und «nicht einsatzbereit» erscheinen im Einsatz beim Fahrzeug auf der Lagekarte (durchgestrichener Marker mit rotem Rand).

## Lage {#lage}

Kartenanbieter, Gewässernetz und Vorgaben für Suchgebiet, Fliessgeschwindigkeit und Markierungen.

**Unwetterwarnungen** (Recht «Karte und Daten»): welche Gefahrentypen ab welcher Stufe erscheinen, ob die Warnungen auch ohne Einsatz auf der Seite «Einsätze» stehen, ob Teilnehmende bei einer neuen oder höheren Warnung eine Meldung erhalten und ein Umkreis um das Warngebiet (0–30 km). «Jetzt abrufen» holt die Warnungen sofort und zeigt Status, Anzahl und Zeitpunkt des letzten Abrufs. Quelle: MeteoSchweiz über MeteoAlarm, Lizenz CC BY 4.0.

## Sicherheit und Umwelt {#sicherheit}

Notruf, Totmann, Richtwerte der Wasserzeit nach Wassertemperatur, Messstationen und Helikopter.

Unter «Pegel und Abfluss» stellst du auch die Warnung bei steigendem Pegel ein: ein oder aus, Anstieg des Abflusses in Prozent, Anstieg des Pegels in Zentimetern (für Stationen ohne Abfluss), Zeitfenster, Umkreis flussaufwärts (0 = keine Stationen flussaufwärts) und Warnung bei höherer Gefahrenstufe. Die Eigenschaft «Schwallbetrieb (Kraftwerk)» für feste Standorte legt die App beim ersten Öffnen der festen Standorte einmal an; weitere Eigenschaften mit der Wirkung «Schwallbetrieb» sind möglich.

Unter «Fliessgeschwindigkeit» stellst du die Driftspanne (Faktoren für Unter- und Obergrenze, Zusatzmarge) und die Meldungen ein (Abweichung in Prozent und mindestens in km/h, Horizont, Änderung des Abflusses in 3 Stunden, höhere Gefahrenstufe, neue Vorhersage, an alle Teilnehmenden). Darunter stehen die Kennlinien der Stationen: Mit der Stationsnummer lässt sich jede Station anzeigen und berechnen. Eine Kennlinie kannst du von Hand setzen (v = a · Q^m) und später auf die berechnete zurücksetzen; berechnete Kennlinien erneuert der Server nachts nach 30 Tagen.

## Konnektivität {#konnektivitaet}

Push, E-Mail-Versand, E-Mail-Alarm (Postfach, Regeln), Funk und Konferenz.

## Erreichbarkeit {#erreichbarkeit}

Probealarme planen, Erreichbarkeit der Geräte als Ampel je Person, Mindestversion der App.

## Checklisten {#checklisten}

Vorlagen für Checklisten je Einsatztyp oder für Material, mit Mängelmeldung. Eine Vorlage gilt für alle Teilnehmenden, für bestimmte Spezialrollen oder für Fahrzeuge bestimmter Arten. Fahrzeuglisten lassen sich zusätzlich «regelmässig» stellen: Sie sind dann alle n Tage ab dem letzten Erledigen fällig. Ohne gewählte Gruppen sind alle mit dem Recht «Checklisten verwalten» zuständig.

## Übungen {#planungen}

Übungen vorbereiten, Übungsplan, Aufgebot, Übungsleitung und Übungselemente (siehe [Übungen und Vorbereitung](planung)).

## Einsatzkonzepte {#konzepte}

Konzepte je Gewässer mit Abschnitten, Zugängen, Posten und Gefahren.

## Dokumentenablage {#ablage}

Ordner, Rechte je Ordner, Versionen, Lesebestätigungen und Vorschläge für die Dokumente der Organisation.

## Fotos {#fotos}

Speicherplatz und Aufbewahrung der Fotos aus Einsätzen.

## Statistik {#statistik}

Auswertung der Einsätze und Übungen, Aufzeichnungen, After Action Reviews und Einsatzarchiv (siehe [Auswertung](auswertung)).

## After Action Review einrichten {#review-einrichtung}

Abschnitte und Fragen des After Action Review und des Einsatzfeedbacks.

## Meine Einsätze einstellen {#einsicht}

Was Einsatzkräfte unter «Meine Einsätze» sehen dürfen (Replay, Log, AAR).

## Anonymisierung {#anonymisierung}

Fristen, nach denen Personendaten beendeter Einsätze anonymisiert werden, und Anonymisierung von Hand.

## Aufzeichnungen {#aufzeichnungen}

Aufzeichnungen der Einsätze für das Replay, mit Aufbewahrung.

## Rechtliches {#rechtliches}

Impressum und Datenschutzerklärung der Organisation; die Seite «Rechtliches» ist ohne Anmeldung erreichbar.

## Datenschutz {#datenschutz}

Datenschutzauszug je Person (PDF oder ZIP) und Export aller Daten der Organisation.

## Partnerorganisationen {#partner}

Vereinbarungen mit Partnerorganisationen: Adresse, Schlüssel, freigegebene Gruppen und Zuordnung der Einsatztypen. «Verbindung testen» prüft beide Richtungen.

Der stille Test prüft einmal am Tag alle aktiven Partner (abschaltbar); «Alle jetzt prüfen» löst ihn sofort aus. Die Ampel zeigt rot ohne Schlüssel oder Verbindung, gelb, wenn noch nicht geprüft oder der Partner keinen unserer Einsatztypen zugeordnet hat (ein Aufgebot käme nicht an), sonst grün.

## AI-Assistent {#assistent}

Anbieter, Schlüssel, Freigabe je Rolle und Einsatztyp, Datenschutzfilter und Tageslimiten des AI-Assistenten.

## Versionen {#versionen}

Angemeldete Geräte der Personen mit der gemeldeten App-Version und die Anzahl Geräte je Version.

## Applikationslog {#applog}

Technisches Protokoll der Organisation: Anmeldungen, externe Dienste, Versionswechsel und Fehler, ohne Inhalte der Einsätze.
