# Verwaltung

Die Bereiche der Verwaltung stehen links in der Organisation, gegliedert nach Kategorien (Personen, Einsatz, Funktionen, Karte & Daten, Auswertung, Übungen, Rechtliches, Dokumente, Konnektivität, System). Ein Klick auf eine Kategorie klappt sie auf oder zu; das Gerät merkt sich, welche offen sind. Das Suchfeld darüber findet einen Bereich nach Namen, Enter öffnet den ersten Treffer. Am Handy steht statt der Navigation eine Auswahlliste. Jeder Bereich braucht ein eigenes Recht; wer es nicht hat, sieht den Bereich nicht. Geprüft wird immer im Server.

Hinweise wie «Gespeichert.» verschwinden nach wenigen Sekunden von selbst; Fehler bleiben stehen. Vor dem Entfernen fragt der Knopf nach («Wirklich entfernen?»).

## Personen {#mitglieder}

Personen aufnehmen (neues Konto mit vorläufigem Passwort oder Einladung eines bestehenden Kontos), Rollen und Gruppen zuweisen, deaktivieren oder entfernen. Passwort und Zwei-Faktor-Anmeldung lassen sich zurücksetzen. Rollen vergeben kann nur, wer selbst mindestens diese Rechte hat.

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

Spezialrollen im Einsatz (Boot, Schwimmer, Sicherung …) und Einstellungen zum Einrücken.

## Vorlagen für Externe {#vorlagen-externe}

Vorlagen für externe Einsatzkräfte wie Polizei, Feuerwehr oder Helikopter, mit Symbol und Farbe.

## Status {#status}

Statusmeldungen und Eintreffzeit der Einsatzkräfte. Die Funktion «Statusmeldungen» schaltest du unter «Funktionen» je Einsatztyp ein.

- **Statusliste**: Name, Farbe, Reihenfolge und ob der Status als verfügbar zählt. Die Systemstatus (Unterwegs, Am Stützpunkt, Vor Ort, Im Auftrag, Im Wasser, Pause, Abgelöst, Kein Standort, Ziel unbekannt) lassen sich umbenennen, aber nicht löschen; eigene Status kommen dazu.
- **Eintreffzeit**: Luftlinie mal Umwegfaktor geteilt durch die gemessene Geschwindigkeit; steht die Person, gilt die eingestellte Geschwindigkeit. Mit einem Routingdienst (OSRM oder Valhalla) rechnet der Server die Fahrzeit über die Strasse; «Verbindung testen» zeigt Antwortzeit, Fahrzeit und Strecke.
- **Je Einsatztyp**: Radien um PLS, Posten, feste Standorte und Markierungen, ab denen jemand «Vor Ort» ist, die Warnung «Ziel unbekannt» und ausgeblendete Status.
- **Ziel je Einrückoption**: PLS, Posten, fester Standort (ein bestimmter oder der nächste) oder kein Ziel, das Folgeziel nach dem Stützpunkt und der Status beim Einrücken.

## Funktionen {#funktionen}

Welche Funktionen der App für die Organisation grundsätzlich zur Verfügung stehen.

## Feste Standorte {#standorte}

Standorte wie Bootshaus, Materialdepot oder Einwasserstellen, die in jedem Einsatz auf der Karte erscheinen.

## Lage {#lage}

Kartenanbieter, Gewässernetz und Vorgaben für Suchgebiet, Fliessgeschwindigkeit und Markierungen.

**Unwetterwarnungen** (Recht «Karte und Daten»): welche Gefahrentypen ab welcher Stufe erscheinen, ob die Warnungen auch ohne Einsatz auf der Seite «Einsätze» stehen, ob Teilnehmende bei einer neuen oder höheren Warnung eine Meldung erhalten und ein Umkreis um das Warngebiet (0–30 km). «Jetzt abrufen» holt die Warnungen sofort und zeigt Status, Anzahl und Zeitpunkt des letzten Abrufs. Quelle: MeteoSchweiz über MeteoAlarm, Lizenz CC BY 4.0.

## Sicherheit und Umwelt {#sicherheit}

Notruf, Totmann, Richtwerte der Wasserzeit nach Wassertemperatur, Messstationen und Helikopter.

Unter «Pegel und Abfluss» stellst du auch die Warnung bei steigendem Pegel ein: ein oder aus, Anstieg des Abflusses in Prozent, Anstieg des Pegels in Zentimetern (für Stationen ohne Abfluss), Zeitfenster, Umkreis flussaufwärts (0 = keine Stationen flussaufwärts) und Warnung bei höherer Gefahrenstufe. Die Eigenschaft «Schwallbetrieb (Kraftwerk)» für feste Standorte legt die App beim ersten Öffnen der festen Standorte einmal an; weitere Eigenschaften mit der Wirkung «Schwallbetrieb» sind möglich.

## Konnektivität {#konnektivitaet}

Push, E-Mail-Versand, E-Mail-Alarm (Postfach, Regeln), Funk und Konferenz.

## Erreichbarkeit {#erreichbarkeit}

Probealarme planen, Erreichbarkeit der Geräte als Ampel je Person, Mindestversion der App.

## Checklisten {#checklisten}

Vorlagen für Checklisten je Einsatztyp oder für Material, mit Mängelmeldung.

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
