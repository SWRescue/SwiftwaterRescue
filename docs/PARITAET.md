# Paritätsliste

Jede Anforderung der PHP-Version (`docs/REQUIREMENTS.md` im Repository `freakinChuck/SwiftwaterRescueApp`) bekommt hier einen Status. Die Umschaltung setzt voraus, dass keine ID mehr «offen» ist (Konzept #315, Abschnitt 13, Entscheid 9).

Stand der Quelle: Commit `3401ebf` vom 2026-12-06, 506 IDs.

| Status | Bedeutung |
|---|---|
| offen | noch nicht im Neubau |
| umgesetzt | im Neubau vorhanden, mit Tests |
| geprüft | vom Auftraggeber abgenommen |
| entfällt | wird nicht übernommen; Begründung in der Spalte «Bemerkung» |

Regeln:
- Ändert sich in der PHP-Version eine Anforderung oder kommt eine dazu (Entscheid 8), wird sie hier im selben Zug nachgeführt.
- Modul und Etappe sind die Zuordnung aus `FACHGEBIETE.md` des Konzepts; sie werden bei der Umsetzung des Moduls geprüft.
- Kurztext gekürzt; massgebend ist der volle Text in `docs/REQUIREMENTS.md` der PHP-Version.

| ID | Modul | Etappe | Status | Kurztext | Bemerkung |
|---|---|---|---|---|---|
| RB-01 | Plattform | 1 | offen | Die App läuft als Web-App im Browser und am Handy, ohne Installation aus einem App-Store (Spec). |  |
| RB-02 | Plattform | 1 | entfällt | Betrieb auf cyon «Webhosting Single»: PHP und MySQL bzw. SQLite, keine WebSockets, kein Dauerprozess, kein … | ersetzt durch ADR 0008 (Azure und Windows/IIS) |
| RB-03 | Plattform | 1 | entfällt | Aktualisierung der Lage per Polling (alle 4 s) statt Push-Verbindung (AG). | ersetzt durch ADR 0007 (SignalR mit Rückfall Long-Polling) |
| RB-04 | Plattform | 1 | umgesetzt | Oberfläche, Texte und Meldungen auf Deutsch in Schweizer Rechtschreibung (AG). | Standardsprache Deutsch (`web/public/i18n/de.json`, Schweizer Rechtschreibung); Serverfehler als stabile Codes, übersetzt im Web (ADR 0009) |
| RB-05 | Plattform | 1 | entfällt | Die Datenbank wird beim ersten Aufruf automatisch angelegt und bei Updates automatisch migriert (AG). | ersetzt durch EF-Migrationen beim Start bzw. im Deployment (ADR 0003, ADR 0004) |
| RB-06 | Plattform | 1 | umgesetzt | Berechtigungen werden immer auf dem Server geprüft; die Oberfläche blendet nur aus (AG). | Rechte als Policies im Server (ADR 0016); Integrationstests prüfen 403 ohne Recht; das Web blendet nur aus |
| RB-07 | Plattform | 1 | entfällt | entfallen: Mehrere Einsätze können parallel laufen (EI-34) | in der PHP-Version entfallen |
| RB-08 | Plattform | 1 | umgesetzt | Nach einem Update laden alle Geräte die neue Version (kein Mischstand aus alten und neuen Dateien) | Angular-Bundles mit Hash im Namen bleiben lange im Zwischenspeicher, alle übrigen Dateien mit `no-cache` (Azure: `staticwebapp.config.json`, IIS: `Zwischenspeicher` in der API, 11e); Hinweis «Neue Version verfügbar» (VS-06) |
| RB-09 | Plattform | 1 | umgesetzt | Zugangsdaten werden nie ins Repository eingecheckt (AG). | `.gitignore` für `appsettings.Production.json` und lokale Einstellungen, Zugangsdaten nur in Konfiguration bzw. Key Vault (ADR 0015) |
| RB-10 | Plattform | 1 | umgesetzt | Auslieferung per Skript aus einem eingecheckten Git-Stand, mit Syntaxprüfung auf dem Server; Konfiguration … | Auslieferung per Workflow `deploy-azure.yml` bzw. `deploy/iis/paket.ps1` aus einem Git-Stand nach Build und Tests in der CI; Konfiguration und Datenbank bleiben, Schema über EF-Migrationen (ADR 0008) |
| RB-11 | Plattform | 1 | offen | Test-, Entwicklungs- und Produktivsystem sind an unterschiedlich umrandeten App-Symbolen erkennbar |  |
| RB-12 | Plattform | 1 | umgesetzt | Übersichtliche Ordnerstruktur im Repository: Web-App und API in einem eigenen Ordner, der dem Webroot auf … | Ordner `src/` (API, Module), `web/` (Angular), `mobile/` (Flutter), `deploy/`, `docs/`, `tests/`; Webroot ist der Build von `web/` |
| RB-13 | Plattform | 1 | umgesetzt | Rückfragen erscheinen überall (Einsatz-App, Verwaltung, «Meine Einsätze») als eigener Dialog im Stil der … | Abweichend gelöst: Rückfragen im Stil der App als zweiter Klick auf denselben Knopf («Wirklich entfernen?»), nie als Browserfenster; Hinweise ohne Klick (VW-03) |
| RB-14 | Plattform | 2 | umgesetzt | Alle Seiten und Antworten der API senden Sicherheits-Header: kein Einbetten in fremde Seiten … | Middleware `SicherheitsHeader` (API, auch IIS) und `staticwebapp.config.json` (Web), HSTS ausser in der Entwicklung |
| RB-15 | Plattform | 1 | umgesetzt | Der Server ruft Adressen aus der Verwaltung, von Partnern oder aus Push-Abos nur auf öffentlichen … | `Netzschutz` prüft die aufgelöste Adresse beim Verbinden (nur öffentliche IP, http/https, keine Weiterleitungen); Ausnahmen nur über die Serverkonfiguration (ADR 0020, ADR 0022) |
| RB-16 | Plattform | 1 | umgesetzt | Ein Gerät kann nur ein Gewässernetz in den Zwischenspeicher laden, das der Server kurz zuvor für dieselbe … | Etappe 5: `Gewaessernetz` nimmt ein Netz vom Gerät nur zu einer offenen Abfrage desselben Kontos an und nur mit Wegen im Ausschnitt (+5 km) |
| KO-01 | Identitaet | 1 | umgesetzt | Anmeldung mit Benutzername und Passwort (Spec). | Anmeldename oder E-Mail-Adresse (Entscheid 07.12.2026) |
| KO-02 | Identitaet | 1 | umgesetzt | Jede Person kann ihr eigenes Passwort ändern (aktuelles Passwort nötig) (AG). |  |
| KO-03 | Identitaet | 1 | umgesetzt | Administratoren setzen Passwörter zurück; die Person wird abgemeldet und muss beim nächsten Login ein … | Zusätzlich «Passwort vergessen» per E-Mail-Link (Entscheid 07.12.2026) |
| KO-04 | Identitaet | 5 | offen | Persönliche Einstellungen auf einer eigenen Seite «Profil»: Profilbild, Passwort, Abmelden, … | Etappe 2: Profil mit Bild, Sprache, Einheit, Farbschema und Geräten, Einsatzfähigkeit und Ausbildung in der Übersicht der Organisation; Push, Übungsmodus, Koordinaten, Navigations-App und AI folgen mit ihren Modulen |
| KO-05 | Identitaet | 1 | umgesetzt | Abmelden löscht den auf dem Gerät gemerkten Stand |  |
| KO-06 | Identitaet | 5 | offen | Das Profil ist in Karten gegliedert (Konto, Alarmierung, Anzeige, AI-Assistent, Rechtliches), je Thema mit … | Etappe 2: Konto und Profil als Karten, Verfügbarkeit und Ausbildung als Karten der Übersicht; Karten Alarmierung, Anzeige, AI mit der Einsatz-App |
| KO-07 | Identitaet | 1 | umgesetzt | Abmelden meldet auch auf dem Server ab: Der Anmeldeschlüssel des Browsers bzw. die Sitzung der App ist … |  |
| KO-08 | Identitaet | 2 | umgesetzt | Die nativen Apps erhalten je Gerät eine eigene Anmeldung: Eine Anmeldung in der App meldet weder den … | Sitzung je Gerät, Liste im Profil mit Abmelden einzeln; Anzeige in der nativen App mit Etappe 5 |
| KO-09 | Identitaet | 5 | offen | Geschwindigkeiten (Fliessgeschwindigkeit, Flussdistanz, Helikopter) erscheinen wahlweise in m/s, in km/h … | Etappe 2: Vorgabe der Organisation und Wahl im Profil; Anzeige und Eingabe mit Lage (Etappe 5) |
| KO-10 | Identitaet | 1 | umgesetzt | Passwortregeln, in der Verwaltung einstellbar (Personen → «Passwortregeln»): Mindestlänge (Standard 10 … | Seite «Passwortregeln» unter Organisation |
| KO-11 | Identitaet | 2 | umgesetzt | Profilbilder nimmt der Server nur als Bild (PNG, JPEG, WebP, GIF als Data-URL) an; Farben der … | Profilbild nur PNG/JPEG/WebP/GIF als Data-URL (höchstens 100 000 Zeichen), Farben der Einsatzgruppen nur #rrggbb; Spezialrollen mit Etappe 3 |
| KO-12 | Identitaet | 1 | umgesetzt | Nach 5 Fehlversuchen für einen Benutzernamen bzw. 30 Fehlversuchen von einer IP-Adresse innert 15 Minuten … | Bremse je IP-Adresse im Speicher der Instanz (ADR 0016) |
| KO-13 | Identitaet | 1 | umgesetzt | Anmeldeschlüssel werden auf dem Server nur als Hash gespeichert. Eine Anmeldung im Browser verfällt nach … |  |
| KO-14 | Identitaet | 1 | umgesetzt | Zwei-Faktor-Anmeldung mit einer Authenticator-App (TOTP, RFC 6238): Jede Person kann sie im Profil … | Abweichung: Organisation kann die Zwei-Faktor-Anmeldung verlangen statt das Einrichten auszuschalten (Entscheid 07.12.2026); native App folgt in Etappe 5 |
| BE-01 | Identitaet | 1 | umgesetzt | Frei definierbare Benutzerrollen mit einer Auswahl an Rechten; eine Person kann mehrere Rollen haben und … |  |
| BE-02 | Identitaet | 1 | umgesetzt | Rechte: Einsätze starten, Übungen starten, jeden Einsatz leiten, Übungen vorbereiten, Benutzer verwalten, … | 32 Rechte aus `PERMS` |
| BE-03 | Identitaet | 1 | umgesetzt | Die Rolle Systemadministrator hat immer alle Rechte, auch künftige, und ist weder änderbar noch … |  |
| BE-04 | Identitaet | 1 | umgesetzt | Niemand kann Rechte vergeben oder Personen bearbeiten, deren Rechte über die eigenen hinausgehen |  |
| BE-05 | Identitaet | 1 | umgesetzt | Eine Rolle kann bei neuen Benutzern vorausgewählt sein |  |
| BE-06 | Identitaet | 4 | umgesetzt | Benutzer entfernen = deaktivieren: abgemeldet, aus dem laufenden Einsatz ausgetragen, Daten bleiben, … | Deaktivieren meldet ab und trägt aus laufenden Einsätzen aus (Log «deaktiviert»); Daten bleiben |
| BE-07 | Identitaet | 4 | offen | Löschen nur für Konten, die sich nie angemeldet haben und in keinen Einsatz- oder Übungsdaten vorkommen … | Etappe 2: Löschen von Einladungen und nie angemeldeten Konten; Einsätze verlangen eine Anmeldung, nie angemeldete Konten kommen höchstens im Aufgebot vor. Prüfung über `IEinsatzVerzeichnis.KommtVorAsync` beim Löschen zusammen mit den Übungsdaten (Etappe 8) |
| BE-08 | Identitaet | 1 | umgesetzt | Die Verwaltung zeigt jeder Person nur die Bereiche, für die sie ein Recht hat | Web: Bereiche der Organisation nach Rechten |
| BE-09 | Identitaet | 2 | umgesetzt | Die Benutzerkarten in der Verwaltung zeigen Status, letzte Anmeldung und Passwort (gesetzt bzw. Wechsel … | Profilbild, Status-Chip, letzte Anmeldung, Passwort und Zwei-Faktor; Rollen und Einsatzgruppen als Chips |
| BE-10 | Identitaet | 2 | umgesetzt | Die Benutzerliste ist nach aktiven und deaktivierten Personen getrennt (deaktivierte eingeklappt) und ab … | Suche immer sichtbar (Name, Anmeldename, E-Mail, Rolle, Gruppe) |
| BE-11 | Identitaet | 1 | offen | Eigenes Recht «Geodaten übernehmen und abgleichen»: Objekte aus OpenStreetMap als feste Standorte … |  |
| BE-12 | Identitaet | 1 | offen | Recht «Fahrzeuge ausserhalb von Einsätzen sehen», wirksam, wenn die Verwaltung die Sichtbarkeit ohne … |  |
| BE-13 | Identitaet | 1 | offen | Spezialrecht «Endgültig löschen»: zusammen mit dem Recht des Bereichs lassen sich auch Elemente löschen, … |  |
| EI-01 | Einsatz | 4 | umgesetzt | Einsatz bzw. Übung starten mit Alarmmeldung; getrennte Knöpfe «Einsatz starten» und «Übung starten», je … | Start mit Typwahl und Meldung; Übungen sind eigene Einsatztypen, der Knopf «Starten» zeigt nur Typen mit Startrecht. Getrennte Knöpfe je Typ in der Einsatz-App mit Etappe 5 |
| EI-02 | Einsatz | 4 | umgesetzt | Der Zeitpunkt des Alarmeingangs kann beim Start übersteuert werden (AG). | Alarmzeit beim Start, nicht in der Zukunft |
| EI-03 | Einsatz | 4 | offen | Die Alarmstufe stellt man je Einsatztyp ein: Kritisch (rote Benachrichtigung, bleibt bis zum Antippen, … | Stufe je Typ wirkt auf Push (Firebase) und Ton im Web; Vibration, Vollbild und kritische Töne mit der nativen App (Etappe 5) |
| EI-04 | Einsatz | 4 | umgesetzt | Annehmen mit einer Einrückoption (z. B. Basis, Anfahrt direkt, Logistik, Koordinator KP Rück); die … | Annahme mit aktiver Einrückoption der Kategorie |
| EI-05 | Einsatz | 4 | umgesetzt | Je Einrückoption einstellbar: Standort teilen, Leitungsrechte, Zählung im Zähler der Einsatzkräfte (AG, #30). | Standort teilen, Leitungsrechte und Zählung wirken im Einsatz |
| EI-06 | Einsatz | 4 | umgesetzt | Ablehnen gibt es nicht mehr; ältere Ablehnungen bleiben in Log und Statistik (AG). | Kein Ablehnen; ältere Ablehnungen übernimmt die Migration mit den Einsatzdaten (Etappe 9) |
| EI-07 | Einsatz | 4 | umgesetzt | Austreten und Wiedereinstieg sind möglich (Spec). | Austreten und Wiedereintritt (Log «wiedereintritt») |
| EI-08 | Einsatz | 4 | offen | Quittierte Alarme bleiben auf dem Gerät quittiert (AG). | Banner im Web wird geschlossen; Quittung auf dem Gerät mit der nativen App (Etappe 5) |
| EI-09 | Einsatz | 4 | umgesetzt | Spezialrollen (z. B. Einsatzleitung, Sicherungsposten, Beobachtungsposten) in der Verwaltung definierbar, … | Spezialrollen im Einsatz setzen (Etappe 3: Verwaltung); Posten und Suchgebiet mit Etappe 5 |
| EI-10 | Einsatz | 4 | umgesetzt | Einsatzleitung = Rolle Einsatzleitung, Einrückoption mit Leitungsrechten, Recht «Jeden Einsatz leiten» … | Leitung über Spezialrolle, Einrückoption, Recht «Jeden Einsatz leiten» oder Start, nur mit Teilnahme; Übungsleitung mit Etappe 8 |
| EI-11 | Einsatz | 4 | umgesetzt | Die Einsatzleitung kann den Einsatz beenden, Einsatzkräfte entfernen und deren Spezialrollen ändern (AG). | |
| EI-12 | Einsatz | 4 | umgesetzt | Einsatztyp überall sichtbar und unterscheidbar, in seiner Farbe; angelegt «Einsatz» rot, «Übung» blau (AG, … | Farbe des Typs in Liste, Einsatz und Alarm |
| EI-13 | Einsatz | 2 | umgesetzt | Einsatzgruppen in der Verwaltung: Name, Farbe, Mitglieder; deaktivieren oder löschen (bisherige Einsätze … | Neue Gruppe erhält eine unbenutzte Farbe; Abwesende markiert mit dem Recht «Abwesenheiten verwalten» |
| EI-14 | Einsatz | 4 | umgesetzt | Beim Start werden Einsatzgruppen aufgeboten; nur ihre Mitglieder werden alarmiert. Bei Einsatztypen, die … | Aufgebot nach Gruppen, Einzelpersonen und «Alle», Prüfung im Server |
| EI-15 | Einsatz | 4 | umgesetzt | Welche Einsatzgruppen eine Person aufbieten darf, legen ihre Benutzerrollen fest; «Alle aufbietbaren … | Etappe 2: Einstellung an der Benutzerrolle; Etappe 4: Prüfung beim Aufbieten |
| EI-16 | Einsatz | 4 | umgesetzt | Einsatztypen sind frei konfigurierbar und erweiterbar (Name, Farbe, Reihenfolge, aktiv); angelegt … | Etappe 3: Einstellungen; Etappe 4: Wirkung im Einsatz. Karten und Symbole je Typ mit Etappe 5 |
| EI-17 | Einsatz | 4 | umgesetzt | Nicht Aufgebotene sehen einen Einsatz nicht und können nicht beitreten. Ausnahmen: Beim Einsatztyp ist … | Sichtbarkeit für zugelassene Gruppen und Beitritt für alle; Übungsleitung mit Etappe 8 |
| EI-18 | Einsatz | 4 | umgesetzt | Die Einsatzleitung kann weitere Gruppen (bei Typen, die das erlauben, auch Personen) oder alle nachbieten; … | Nachbieten alarmiert nur neu Aufgebotene |
| EI-19 | Einsatz | 4 | umgesetzt | Jede Person kann sich selbst abwesend melden oder ihre Einsatzfähigkeit vorübergehend aussetzen (von–bis … | Abwesende und Ausgesetzte werden nicht alarmiert und sind beim Aufbieten markiert |
| EI-20 | Einsatz | 2 | umgesetzt | Personen mit dem Recht «Abwesenheiten verwalten» erfassen, ändern und beenden Abwesenheiten aller Personen … | Nur Einträge, die ausschliesslich für die eigene Organisation gelten (ADR 0017) |
| EI-21 | Einsatz | 4 | umgesetzt | Abwesenheiten sind bei der Zuteilung der Einsatzgruppen und beim Aufbieten ersichtlich (je Person und … | Einsatzfähige je Gruppe und Abwesende bei den Einzelpersonen |
| EI-22 | Einsatz | 4 | entfällt | entfallen: Die Vorauswahl der Einsatzgruppen steht beim Einsatztyp (EI-16) | in der PHP-Version entfallen |
| EI-23 | Einsatz | 4 | umgesetzt | Einzelpersonen fürs Aufgebot werden aus einer filterbaren Liste aller Personen gewählt, ohne Texteingabe | Filterbare Liste ohne Texteingabe der Namen |
| EI-24 | Einsatz | 2 | umgesetzt | In der Verwaltung steht beim Namen einer Person ein Farbpunkt je Einsatzgruppe (Benutzer, Einsatzgruppen, … | Personen, Einsatzgruppen, Abwesenheiten, Ausbildung, Kalender; weitere Listen mit ihren Modulen |
| EI-25 | Einsatz | 4 | umgesetzt | Läuft ein Einsatz, den man sehen darf, aber nicht angenommen hat (auch nach dem Verlassen), steht oben auf … | Web: Hinweis in der Liste und über der Karte (öffnet das Fenster «Einsatz») – 11d |
| EI-26 | Einsatz | 4 | umgesetzt | Die Stufe der Meldungen stellt man je Einsatztyp und Meldungstyp ein: Alarm (EI-03), Nachrichten (auch … | Stufen je Meldungstyp für Alarm, Nachrichten und Ende |
| EI-27 | Einsatz | 4 | umgesetzt | Einsatztypen lassen sich als Sekundäreinsatz einstellen: Er startet ohne Alarm (kein Push, kein Alarm in … | Sekundäreinsätze ohne Alarm und Push; eigene Karte in der Einsatz-App mit Etappe 5 |
| EI-28 | Einsatz | 4 | offen | Ein Sekundäreinsatz kann sich beim Start auf einen beendeten, nicht anonymisierten Einsatz der letzten 30 … | Bezug beim Start mit Prüfung (beendet, letzte 30 Tage); Übernahme von PLS, Fliessgeschwindigkeit und Rettlingen mit Etappe 5 |
| EI-29 | Einsatz | 4 | umgesetzt | Einsatztypen gehören zu einer Kategorie: Primäreinsätze (mit Alarmierung) und Sekundäreinsätze (ohne … | |
| EI-30 | Einsatz | 4 | umgesetzt | Einrückoptionen und Spezialrollen gelten je für eine Kategorie. Sekundäreinsätze haben eigene (angelegt: … | Server lehnt Einrückoptionen und Rollen anderer Kategorien ab |
| EI-31 | Einsatz | 4 | offen | Sekundäreinsätze lassen sich planen wie vorbereitete Übungen (Typ mit «Planung erlaubt»), mit Einsatzplan … | Planungen mit Etappe 8 (Übungen) |
| EI-32 | Einsatz | 4 | umgesetzt | Dritte Kategorie «Freies Ereignis» (z. B. Veranstaltung, Bereitschaft): Alarmstufe frei wählbar wie bei … | Freie Ereignisse mit Alarmstufe und Bezug; Planung mit Etappe 8 |
| EI-33 | Einsatz | 4 | offen | Die Verwaltung nennt vorbereitete Übungen und geplante Einsätze gemeinsam «Planungen» (Kategorie und … | teilweise: Modul `Planungen` für Typen mit «Planungen erlaubt»; geplante Einsätze (Sekundär) offen |
| EI-34 | Einsatz | 4 | umgesetzt | Mehrere Einsätze können parallel laufen; ein weiterer Einsatz (bzw. eine Planung) lässt sich auch starten, … | |
| EI-35 | Einsatz | 4 | offen | Laufen mehrere Einsätze, wählt man im Menü (Karte «Laufende Einsätze») den angezeigten; die Wahl bleibt … | Web: Liste der Einsätze, Alarm zu anderem Einsatz als Banner; Auswahl «Laufender Einsatz» im Menü der Karte (11d). Merken der Wahl auf dem Gerät offen |
| EI-36 | Einsatz | 4 | umgesetzt | Man nimmt höchstens an einem Einsatz gleichzeitig teil: Wer einen anderen annimmt, verlässt nach Rückfrage … | Wechsel mit Bestätigung und Log; Standort geht an den Einsatz mit Teilnahme |
| EI-37 | Einsatz | 4 | offen | Die Lage der übrigen laufenden Einsätze (PLS, Markierungen, Bereiche, Linien, Rettlinge mit Standort, … | Teilweise in 11d: PLS und Rettling-PLS der übrigen laufenden Einsätze blass auf der Karte; Markierungen, Externe, Einsatzkräfte und Ausblenden je Einsatz offen |
| EI-38 | Einsatz | 4 | umgesetzt | Jede Person kann regelmässige Einsatzzeiten festlegen, je Regel Wochentage, Uhrzeit von–bis (auch über … | Etappe 2: Regeln; Etappe 4: ausserhalb der Einsatzzeit kein Alarm. Nativ mit Etappe 5 |
| EI-39 | Einsatz | 2 | umgesetzt | Mit dem Recht «Abwesenheiten verwalten» erfasst, ändert und entfernt man die Regeln aller Personen in der … | Filter «Nur nicht einsatzfähige» |
| EI-40 | Einsatz | 8 | offen | Kalender (admin.html#kalender, ohne Verwaltungsrecht): Monatsansicht und Liste mit allen terminlichen … | Etappe 2: Monatsansicht mit Abwesenheiten, Regeln und Ausbildungen; Einsätze im Kalender und Übungsplan mit Etappe 8 |
| EI-41 | Einsatz | 4 | offen | Die Alarm-Meldung (Web-App rote Benachrichtigung, native App Vollbild) erscheint bei jedem Einsatztyp und … | Web: Banner bei jeder Stufe mit Ton gemäss Stufe; Annehmen direkt aus dem Banner und Vollbild nativ mit Etappe 5 |
| EI-42 | Einsatz | 4 | offen | Persönlicher Testalarm im Profil (Karte «Alarmierung»): Stufe wählen (Kritisch, Hoch, Normal, Leise), nach … | Testalarm an sich selbst (Web und Push), sofort statt nach 30 s und ohne Abbrechen; im Profil mit Etappe 5 |
| KA-01 | Lage | 5 | umgesetzt | Karte im Vollbild; alle Bedienelemente in einem versteckten Menü (☰) (AG). | Web: Lagekarte im Vollbild mit Menü und Seitenfenstern |
| KA-02 | Lage | 5 | umgesetzt | Grundkarte swisstopo Luftbild (Standard), umschaltbar auf die in der Verwaltung eingeschalteten … | Web; Wahl pro Gerät |
| KA-03 | Lage | 5 | offen | Fenster «Ansicht»: Grundkarte und je Kategorie ein Häkchen (Einsatzkräfte, Externe, Rettlinge, PLS, … | teilweise: Grundkarte und Ebenen inkl. Messstationen und Helikopter; Unwetterwarnungen (11g); Fahrzeuge offen |
| KA-04 | Lage | 5 | umgesetzt | Karte drehbar (zwei Finger, Shift + Mausrad, Kompass); Klick auf den Kompass richtet nach Norden aus (AG). | Web: leaflet-rotate, zwei Finger, Shift + Mausrad, rechte Maustaste; Kompassknopf unten rechts richtet nach Norden (11f) |
| KA-05 | Lage | 5 | umgesetzt | Startansicht beim Öffnen eines Einsatzes: Übersicht über alle aktiven Positionen (AG). | Web: Startansicht über Suchgebiet, PLS und Einsatzkräfte (`fokusPunkte`, 11f) |
| KA-06 | Lage | 5 | umgesetzt | Kamerafokus: Suchgebiet (ganz und je Teilgebiet), Einsatzkräfte, Auto-Übersicht (hält alle sichtbaren … | Web: «Kamerafokus» im Fenster «Ansicht» (Suchgebiet, Einsatzkräfte, Auto-Übersicht bis zum Verschieben) und je Teilgebiet im Fenster «Suchgebiet» (11f) |
| KA-07 | Lage | 5 | offen | Kartenknöpfe rechts unten einklappbar; eingeklappt zeigen sie die Summe der roten Zähler |  |
| KA-08 | Lage | 5 | umgesetzt | Die Seite selbst scrollt und zoomt nie, nur die Karte | Web: Lagekarte fest positioniert, `overflow: hidden`, `touch-action: none`; nur die Karte zoomt |
| KA-09 | Lage | 5 | umgesetzt | Am Handy decken Seitenfenster die Kartenknöpfe ab (AG). | Web: Seitenfenster liegen über den Kartenknöpfen (z-index), am Handy in voller Breite |
| KA-10 | Lage | 5 | offen | Startansicht beim Öffnen der App ohne laufenden Einsatz: eigener Standort und alle eingeblendeten festen … |  |
| KA-11 | Lage | 5 | offen | Das Menü (☰) zeigt im Einsatz oben den Einsatz mit Alarmzeit, Alarmstufe, PLS, Fliessgeschwindigkeit, … |  |
| KA-12 | Lage | 5 | offen | Wird eine Benachrichtigung zum laufenden Einsatz geöffnet (Alarm, Nachricht, Entfernen; als … |  |
| KA-13 | Lage | 5 | umgesetzt | Kartenanbieter (#106): Katalog freier Anbieter ohne Schlüssel mit Angabe von Abdeckung, Lizenz, … | Katalog im Modul Lage |
| KA-14 | Lage | 5 | offen | Eigene OSM-Karte (#106): Vektorkarte aus OpenStreetMap als PMTiles-Datei auf dem eigenen Webserver, ohne … | eigene PMTiles-Karte noch nicht |
| KA-15 | Lage | 5 | umgesetzt | Kartenanbieter in der Verwaltung einstellbar: ein/aus, Reihenfolge, Standard, Test einer Beispielkachel im … | Verwaltung → Lage; je Einsatztyp |
| KA-16 | Lage | 5 | umgesetzt | Geodaten-Ebene: Objekte am Gewässer aus OpenStreetMap (Wehre, Staumauern, Kraftwerke, Schleusen, Brücken … | Geodaten-Ebene mit Übernahme als fester Standort (Recht `geo`) |
| KA-17 | Lage | 5 | umgesetzt | Richtungskegel am eigenen Standort (#317): Am blauen Punkt zeigt ein nach aussen verblassender blauer … | Web: Kegel als gedrehte Marke (rotateWithView), Kompass `deviceorientationabsolute` nur bei eingeblendetem Kegel, sonst GPS-Richtung; Ansicht pro Gerät (11f) |
| EK-01 | Einsatz | 4 | umgesetzt | Teilnehmende teilen ihren Standort (sofern die Einrückoption es vorsieht) und können ihn manuell setzen … | Standort teilen im Web (alle 20 s, gemäss Einrückoption); von Hand setzen im Menü der Karte (`manuell`) – 11d |
| EK-02 | Einsatz | 4 | offen | Fenster «Einsatzkräfte»: Liste nach Spezialrolle gruppiert (Reihenfolge wie in der Verwaltung, ohne Rolle … | Liste mit Spezialrolle und Einrückoption; Gruppierung und Zähler am Knopf mit Etappe 5 |
| EK-03 | Einsatz | 4 | umgesetzt | «Zentrieren» und «Folgen» je Person; Folgen endet über ✕, beim Verschieben von Hand und beim Austreten (AG). | «Zentrieren» und «Folgen» in der Personeninfo; Folgen endet über ✕, beim Verschieben und wenn die Person nicht mehr teilnimmt – 11d |
| EK-04 | Einsatz | 4 | umgesetzt | «Mein Standort» unten im Menü immer in LV95 und WGS84 Grad/Min/Sek | «Mein Standort» unten im Menü: LV95 und WGS84 Grad/Min/Sek mit Genauigkeit (`lv95Text`, `gms`) – 11d |
| EK-05 | Einsatz | 4 | umgesetzt | Fahrten mit Fahrzeug werden erkannt und im Log festgehalten («fährt von A nach B, ca. X km Luftlinie, Ø Y … | Serverseitig in `StandortHandler`/`Teilnahme.FahrtVerfolgen` (ab 7 m/s, Ende nach 90 s, alle 10 min «unterwegs», ab 500 m); Ortschaften aus dem Ortschaftenverzeichnis von swisstopo, ohne Antwort ohne Ort; Logarten `fahrt*` – 11d |
| EK-06 | Einsatz | 4 | umgesetzt | «Suchgebiet erreicht» wird geloggt (AG). | Web erkennt das Suchgebiet am eigenen Standort (`imSuchgebiet`), meldet es mit `POST /suchgebiet-erreicht`; einmal je Teilnahme im Log – 11d |
| EK-07 | Einsatz | 4 | umgesetzt | Der eigene Standort ist immer gesondert auf der Karte sichtbar (blauer Punkt mit Genauigkeitskreis), auch … | Eigener Standort als blauer Punkt mit Genauigkeitskreis auf der Lagekarte, auch ohne Teilen – 11d |
| EK-08 | Einsatz | 4 | umgesetzt | Im Einsatz erscheint man selbst nur als blauer Punkt, nicht zusätzlich mit dem eigenen Personen-Icon; ohne … | Mit eigenem Standort kein zusätzliches Personensymbol – 11d |
| EK-09 | Einsatz | 4 | umgesetzt | Personeninfo: Antippen einer Einsatzkraft (auch Externe) auf der Karte öffnet ein Infofenster mit … | Personeninfo im Auswahlfenster: Name, Spezialrolle, Einrückoption, Status, Standortzeit, Eintreffzeit, «Zentrieren», «Folgen»; Externe mit Rolle und Beschreibung. Profilbild und Gruppen folgen mit der nativen App – 11d |
| EK-10 | Einsatz | 4 | offen | Direktanruf: Jede Person kann eine Telefonnummer hinterlegen (im Profil, sofern die Verwaltung das … | Telefonnummer im Profil und Anrufen im Einsatz mit Etappe 5 |
| EX-01 | Einsatz | 4 | offen | Einsatzkräfte ohne App-Konto mit festem Standort (z. B. Posten anderer Organisationen), erfasst, … | Erfassen und entfernen durch die Einsatzleitung (auch aus Vorlage); Verschieben auf der Karte mit Etappe 5 |
| EX-02 | Einsatz | 4 | umgesetzt | Vorlagen in der Verwaltung (Name, Beschreibung, Spezialrolle, Kürzel, Farbe, optional Standort in … | Etappe 3: Verwaltung; Etappe 4: Übernahme beim Erfassen |
| EX-03 | Einsatz | 4 | umgesetzt | Eigene Darstellung auf der Karte (eckig, gestrichelt, Farbe, Kürzel); Posten-Rollen begrenzen das Suchgebiet | Externe eckig und gestrichelt mit Farbe und Kürzel; Posten-Rollen begrenzen das Suchgebiet (`posten()`) – 11d |
| EX-04 | Einsatz | 4 | umgesetzt | Ein- und ausschaltbar als Funktion | Funktion `ext` |
| SG-01 | Lage | 5 | umgesetzt | Point last seen (PLS) des Einsatzes optional; die Einsatzleitung setzt, verschiebt oder entfernt ihn | Berechnung im Client (ADR 0020) |
| SG-02 | Lage | 5 | umgesetzt | Jeder Rettling kann einen eigenen PLS mit Zeitpunkt haben | Berechnung im Client (ADR 0020) |
| SG-03 | Lage | 5 | umgesetzt | Ein PLS gilt immer mit Zeitpunkt (Beginn der Drift), Standard Alarmeingang | Berechnung im Client (ADR 0020) |
| SG-04 | Lage | 5 | umgesetzt | Fliessgeschwindigkeit: von allen Teilnehmenden manuell setzbar (AG; BAFU-Vorschlag auf Wunsch entfernt). | Berechnung im Client (ADR 0020) |
| SG-05 | Lage | 5 | umgesetzt | Das Suchgebiet folgt dem Flusslauf (OSM-Gewässernetz), Ufergebiet 30 m je Seite, Länge aus … | Berechnung im Client (ADR 0020) |
| SG-06 | Lage | 5 | umgesetzt | An Gabelungen folgt das Suchgebiet allen Armen | Berechnung im Client (ADR 0020) |
| SG-07 | Lage | 5 | umgesetzt | Das Suchgebiet endet am ersten Sicherungs- bzw. Beobachtungsposten auf dem jeweiligen Arm, auch wenn er … | Berechnung im Client (ADR 0020) |
| SG-08 | Lage | 5 | umgesetzt | Mehrere PLS ergeben die Vereinigung ihrer Gebiete; es zählen nur vermisste Rettlinge; Hinweis mit … | Berechnung im Client (ADR 0020) |
| SG-09 | Lage | 5 | umgesetzt | Rückfall ohne Gewässernetz: Kreis um den PLS (AG). | Berechnung im Client (ADR 0020) |
| SG-10 | Lage | 5 | umgesetzt | Gewässernetz über den Server mit Cache, Sperre gegen doppelte Abfragen, abgelaufene Daten als Rückfall, … | Modul Geodaten, Cache und Ergebnis der Abfrage vom Gerät (ADR 0020) |
| SG-11 | Lage | 5 | umgesetzt | Statistik der Overpass-Abfragen je Server und Quelle, zurücksetzbar | Plattform → Geodaten-Quellen |
| SG-12 | Lage | 5 | umgesetzt | Zugriff auf Overpass gesamt und je Server abschaltbar | Plattform → Geodaten-Quellen |
| SG-13 | Lage | 5 | umgesetzt | Hauptquelle für das Gewässernetz ist eine eigene PostGIS-Datenbank mit dem OSM-Auszug der Schweiz … | durch SG-16 abgelöst; PostGIS als einstellbare Quelle |
| SG-14 | Lage | 5 | umgesetzt | PostGIS in der Verwaltung einstellbar (Verbindung, Tabelle, Verschlüsselung, Passwort nie sichtbar), mit … | Verbindung nur in der Konfiguration (ADR 0015), Test in der Plattform |
| SG-15 | Lage | 5 | umgesetzt | Weitere Quelle für das Gewässernetz: die PostGIS-API … | Schlüssel nur in der Konfiguration (ADR 0015) |
| SG-16 | Lage | 5 | umgesetzt | Die Reihenfolge der Quellen (PostGIS direkt, PostGIS-API, Overpass-Server) ist in der Verwaltung … | Plattform → Geodaten-Quellen |
| SG-17 | Lage | 5 | umgesetzt | Flusssperren: Feste Standorte mit einer Eigenschaft der Wirkung «begrenzt Suchgebiet» (z. B. … | Berechnung im Client (ADR 0020) |
| SG-18 | Lage | 5 | umgesetzt | Die Einsatzleitung schaltet die Flusssperren im laufenden Einsatz für alle oder für einzelne Standorte aus … | |
| SG-19 | Lage | 5 | umgesetzt | ETA des Suchgebiets: Bei Einsatzkräften mit Standort, externen Einsatzkräften, Markierungen, Bereichen, … | Berechnung im Client (ADR 0020) |
| SG-20 | Lage | 5 | umgesetzt | Abgesuchte Strecken (#243): Die Karte zeigt, welche Strecken des Suchgebiets schon abgesucht wurden. Das … | Raster serverseitig aus Standortmeldungen |
| SG-21 | Lage | 5 | umgesetzt | Kartenebene «Abgesuchte Strecken» (im Fenster «Ansicht» ein- und ausblendbar): grün = abgesucht, die Farbe … | |
| SG-22 | Lage | 5 | umgesetzt | Die Einsatzleitung kann Abschnitte und ganze zusammenhängende Strecken von Hand als «abgesucht», «nicht … | |
| SG-23 | Lage | 5 | umgesetzt | Der Hinweis zum Suchgebiet nennt den Anteil des Abgesuchten, die Gesamtlänge und die grösste Lücke mit … | |
| SG-24 | Lage | 5 | umgesetzt | Verwaltung → Funktionen → «Abgesuchte Strecken»: Sichtweite über das Ufergebiet hinaus und Zeit bis zum … | Verwaltung → Lage → Funktionen |
| SG-25 | Lage | 5 | offen | Das gespeicherte Standortraster (Zeitpunkt und wer) erscheint im Datenschutzauszug, wird mit dem Einsatz … | Raster gespeichert und anonymisierbar; Datenschutzauszug und Bereinigung mit Etappe 9 |
| SG-26 | Lage | 5 | offen | Offen: Abdeckung im Replay über die Zeit | mit dem Replay (Etappe 9) |
| RE-01 | Einsatz | 4 | umgesetzt | Mehrere Rettlinge pro Einsatz mit Name und Beschreibung; ohne Namen «Unbekannter Rettling» fortlaufend … | Fortlaufende Nummer; «Unbekannter Rettling» übersetzt die Oberfläche |
| RE-02 | Einsatz | 4 | umgesetzt | Erfassen, bearbeiten, Fundort markieren (eigener Standort oder Karte) und «gerettet» melden bzw. … | Erfassen, gerettet und zurücknehmen durch Teilnehmende, entfernen durch die Leitung; Fundort über die Karte (Personeninfo des Rettlings) – 11d |
| RE-03 | Einsatz | 4 | offen | Fenster «Rettlinge» gruppiert Vermisst → Standort bekannt → Gerettet (einklappbar), Zähler = nicht … | Liste mit Stand; Gruppierung und Zähler im Seitenfenster mit Etappe 5 |
| RE-04 | Einsatz | 4 | offen | Je Rettling eine Knopfzeile (Fundort, Gerettet, Suchgebiet, Zeigen, Navigation, ⋯); unter ⋯ Fundort … | Mit Etappe 5 (Karte) |
| NA-01 | Einsatz | 4 | umgesetzt | Nachrichten an Personen, die den Einsatz angenommen haben; alle Teilnehmenden sehen alle Nachrichten, … | Alle Teilnehmenden sehen alle Nachrichten; benachrichtigt werden die gewählten, ohne Auswahl alle |
| NA-02 | Einsatz | 4 | umgesetzt | Senden pro Spezialrolle berechtigbar; für Personen ohne Rolle über eine Einstellung; die Einsatzleitung … | |
| NA-03 | Einsatz | 4 | umgesetzt | Optional lesen auch nicht Teilnehmende alle Nachrichten (nur lesend, ohne Benachrichtigung) (AG). | Einstellung «alle Nachrichten lesen» aus Etappe 3 |
| NA-04 | Einsatz | 4 | offen | Eigenes Seitenfenster mit Zähler für Ungelesenes; an einen selbst gerichtete sind markiert (AG). | Zähler Ungelesenes und Markierung im Web; Seitenfenster mit Etappe 5 |
| NA-05 | Einsatz | 4 | offen | Nachrichten speichern den Standort der sendenden Person und können eine Kartenmarkierung tragen (eigener … | Standort wird gespeichert; Kartenmarkierung mit Etappe 5 |
| MB-01 | Lage | 5 | umgesetzt | Die Einsatzleitung setzt Markierungen (Punkt) und Bereiche (Polygon, 3–200 Eckpunkte) mit Bezeichnung und … | |
| MB-02 | Lage | 5 | offen | Fenster «Markierungen» in drei Gruppen: PLS, «Lage» (Markierungen, Bereiche und Linien der Einsatzleitung … | teilweise: Gruppen PLS, Lage und feste Standorte; Zusammenklappen pro Gerät fehlt |
| MB-18 | Lage | 5 | offen | Im Fenster «Markierungen» stehen die festen Standorte während eines Einsatzes mit Suchgebiet getrennt «Im … | Distanz einstellbar; Aufteilung im Fenster «Markierungen» fehlt |
| MB-03 | Lage | 5 | umgesetzt | Feste Standorte: in der Verwaltung gepflegte Orte (Name, Beschreibung, Kürzel, Farbe, Standort, … | Verwaltung → Feste Standorte |
| MB-04 | Lage | 5 | offen | Vorbereitete Übungen wählen, welche festen Standorte gelten (alle aktiven oder eine Auswahl), und können … | mit den vorbereiteten Übungen (Etappe 8) |
| MB-05 | Lage | 5 | offen | Feste Standorte stehen auch ohne laufenden Einsatz auf der Karte der Einsatz-App (alle aktiven … | Karte ohne Einsatz fehlt noch |
| MB-06 | Lage | 5 | offen | Auswahl- und Vorschaukarten der Verwaltung sind gross genug zum Wählen und bieten alle Kartenanbieter zur … | Auswahlkarte in der Verwaltung fehlt; Koordinaten als Text |
| MB-07 | Lage | 5 | offen | Kategorien fester Standorte (z. B. Bootseinwasserungen, Magazine): in der Verwaltung angelegt, je Standort … | Kategorien mit Standard umgesetzt; Wahl wird pro Gerät statt pro Person gespeichert |
| MB-10 | Lage | 5 | umgesetzt | Namen fester Standorte: Im Fenster «Ansicht» lässt sich unter «Feste Standorte» einstellen, ob die Namen … | Web: «Namen fester Standorte auf der Karte» im Fenster «Ansicht» (pro Gerät, Standard an); sonst Name beim Darüberfahren (11f) |
| MB-09 | Lage | 5 | umgesetzt | Reihenfolge fester Standorte: In der Verwaltung lassen sich die Kategorien und innerhalb jeder Kategorie … | |
| MB-08 | Lage | 5 | umgesetzt | Feste Bereiche: Ein fester Standort kann statt eines Punkts eine Fläche sein (3–200 Eckpunkte, in der … | |
| MB-11 | Lage | 5 | umgesetzt | Feste Linien, z. B. Fahrrinnen: Ein fester Standort kann statt eines Punkts oder einer Fläche eine Linie … | |
| MB-12 | Lage | 5 | umgesetzt | Linien im Einsatz: Die Einsatzleitung zeichnet neben Markierungen und Bereichen auch Linien (2–200 Punkte … | |
| MB-13 | Lage | 5 | umgesetzt | Einsatzsymbole: Beim Setzen einer Markierung wählt die Einsatzleitung ein Symbol (Suche, «Zuletzt … | Symbole in `web/public/sym`; Ein- und Ausschalten in Verwaltung → Lage |
| MB-14 | Lage | 5 | umgesetzt | Eigenschaften fester Standorte: in der Verwaltung gepflegt (Name, Symbol, Farbe, Wirkung «nur Anzeige», … | |
| MB-15 | Lage | 5 | offen | Navigationspunkte: Ein fester Standort kann bis zu 10 Navigationspunkte mit Kommentar haben (z. B. … | Navigationspunkte gepflegt; Auswahl mit 🧭 fehlt (WZ-02) |
| MB-16 | Lage | 5 | offen | Vorbereitungsansicht «Geodaten übernehmen» (Verwaltung → Karte & Daten): Objekte am Gewässer aus … | Übernahme aus der Lagekarte; eigene Vorbereitungsansicht in der Verwaltung fehlt |
| MB-17 | Lage | 5 | offen | Abgleich mit der Quelle: Übernommene Standorte bleiben mit dem OSM-Objekt verknüpft und werden täglich … | Abgleich auf Knopfdruck umgesetzt; täglicher Lauf im Hintergrund fehlt |
| WZ-01 | Lage | 5 | umgesetzt | Flussdistanz: zwei Punkte antippen, Distanz entlang Gewässer und Luftlinie, Richtung, Koordinaten, … | Vergleichsgeschwindigkeiten in Verwaltung → Lage |
| WZ-02 | Lage | 5 | umgesetzt | Navigation: Knopf 🧭 bei allen Positionen öffnet die Navigations-App (Google Maps, Apple Karten, Waze, … | Web: Knopf 🧭 bei jeder Auswahl und bei Navigationspunkten fester Standorte; App pro Gerät wählbar unter den in der Verwaltung erlaubten (11f) |
| WZ-03 | Lage | 5 | umgesetzt | Koordinaten in allen Listen im gewählten System (LV95 Standard, LV03, WGS84 dezimal, WGS84 Grad/Min/Sek, … | Web: Koordinaten der Auswahl und des eigenen Standorts im gewählten System, Standard der Verwaltung, pro Gerät übersteuerbar (11f) |
| WZ-04 | Lage | 5 | umgesetzt | Die Flussdistanz nennt feste Standorte mit Wirkung «Warnung» oder «begrenzt Suchgebiet», die der Weg passiert | Web: feste Standorte mit Wirkung «Warnung» oder «Sperre» bis 60 m vom Weg (`standorteAmWeg`, 11f) |
| HE-01 | Mittel | 6 | umgesetzt | Luftfahrzeuge aus offenen ADS-B-Daten auf der Karte, über den Server abgefragt |  |
| HE-02 | Mittel | 6 | umgesetzt | Hauptschalter, Ein/Aus je Einsatz mit Vorauswahl je Art; die Einsatzleitung schaltet im Einsatz um |  |
| HE-03 | Mittel | 6 | umgesetzt | Konfigurierbar: Quellen (nur gratis und ohne Schlüssel), Filter (Rettungshelikopter, Helikopter, alle), … |  |
| HE-04 | Mittel | 6 | umgesetzt | Abfrage nur in der Relevanzzone um PLS, Einsatzkräfte, Rettlinge, Markierungen und Bereiche (#73); weit … |  |
| HE-05 | Mittel | 6 | umgesetzt | Auch ohne Einsatz: Helikopter im einstellbaren Umkreis um die aktiven permanenten festen Standorte, für … |  |
| FU-01 | Einsatzkonfiguration | 3 | umgesetzt | In der Verwaltung je Einsatztyp ein- und ausschaltbar: Suchgebiet, Rettlinge, Nachrichten, Markierungen & … | Seite «Funktionen» (Matrix je Einsatztyp), `FunktionenAus` am Typ |
| FU-02 | Einsatzkonfiguration | 3 | umgesetzt | Gilt sofort, auch im laufenden Einsatz; der Server liefert keine Daten ausgeschalteter Funktionen und … | Speichern wirkt sofort; alle Routen des Einsatzes prüfen die Funktion im Server |
| FU-03 | Einsatzkonfiguration | 3 | umgesetzt | Neue Funktionen sind standardmässig eingeschaltet | Liste der ausgeschalteten Funktionen, neue sind damit eingeschaltet (ADR 0018) |
| LO-01 | Auswertung | 9 | umgesetzt | Einsatzlog mit Beitritt, Rollen, Fahrten, Suchgebiet erreicht, Nachrichten im Volltext, Markierungen, … | 9i und 11d: Nachrichten im Volltext, Gross-Modus; Fahrten (mit Ortsnamen, ohne Koordinaten) und «Suchgebiet erreicht» im Einsatzlog (11d) |
| LO-02 | Auswertung | 9 | umgesetzt | Einsatzstatistik in der Verwaltung mit Filter nach Einsatztyp (gemerkt), Kennzahlen je Typ getrennt (AG, #90). | Verwaltung «Statistik», Reiter Einsätze: `GET /verwaltung/statistik/einsaetze` (Recht `stats`), Kennzahlen je Typ, Typfilter im Browser gemerkt (ADR 0031) |
| LO-03 | Auswertung | 9 | umgesetzt | Anonymisierte Anzeige von Log und Replay sowie endgültiges Anonymisieren beendeter Einsätze (getrennt für … | 9e |
| LO-04 | Auswertung | 9 | umgesetzt | «Meine Einsätze»: Teilnehmende sehen Log und Replay ihrer beendeten Einsätze, je nach Einstellung aus, … | «Meine Einsätze» (`/meine/einsaetze`, Log und Replay je beendetem Einsatz), Einsicht aus, anonym oder vollständig über `Einsichtseinstellungen` (ADR 0031) |
| LO-05 | Auswertung | 9 | umgesetzt | Statistik pro Person: Filter nach Art, Zeitraum (gesamt, Kalenderjahr, von–bis) und Einsatz; je Person … | 9d und 11e: `GET /verwaltung/statistik/personen` mit Filter, Einsatzzeit, Reaktionszeit, Strecke zu Fuss, Fahrten (Anzahl, km), «Suchgebiet erreicht», Einrückoptionen, Monatsbalken, CSV |
| LO-06 | Auswertung | 9 | umgesetzt | Meine Statistik: Jede Einsatzkraft sieht unter «Meine Einsätze» die eigene Statistik (Einsätze, Übungen, … | 9d und 11e: `GET /meine/einsaetze/statistik` mit denselben Kennzahlen inkl. Fahrten und «Suchgebiet erreicht» |
| LO-07 | Auswertung | 9 | umgesetzt | Anonymisierung in Stufen, einzeln in der Verwaltung einstellbar (angeboten ja/nein, automatisch nach N … | 9e |
| LO-08 | Auswertung | 9 | umgesetzt | Massenanonymisierung: beendete Einsätze nach Art und Zeitraum filtern, mehrere oder alle wählen und … | 9e |
| LO-09 | Auswertung | 9 | umgesetzt | Automatische Anonymisierung: fällige Stufen werden ohne Cron bei Aufrufen der App angewendet und im … | 9e |
| LO-11 | Auswertung | 9 | umgesetzt | Vor der ersten Stufe der Anonymisierung (von Hand, als Masse oder automatisch) wird ein freigegebenes … | 9f: freigegebenes Review als PDF (`Reviewsicherung`) vor der ersten Stufe ausser Aufzeichnung, abrufbar mit `aar_arch` (ADR 0033) |
| LO-12 | Auswertung | 9 | umgesetzt | Die Verwaltung stellt ein, welche Knöpfe Einsatzkräfte unter «Meine Einsätze» sehen: Log, Replay, After … | Verwaltung «Einsicht» (`GET`/`PUT /verwaltung/einsicht`, Recht `cfg_my`): Log, Replay, AAR, AAR Word, AAR PDF; die AAR-Knöpfe wirken mit dem AAR (9f) |
| LO-13 | Auswertung | 9 | umgesetzt | Ob das Einsatzlog im After Action Review steht, legt allein die Einrichtung fest; Ansicht und … | 9f: Einrichtung `/verwaltung/review-einrichtung` (Recht `aar_cfg`) legt Abschnitte inkl. Log fest; Erfassen, Freigeben, Bilder, Word und PDF auf dem Server (ADR 0033) |
| LO-14 | Auswertung | 9 | umgesetzt | Wer das Recht auf gesicherte After Action Reviews hat, kann das gesicherte PDF auch unter «Meine Einsätze» … | 9f: `GET /meine/einsaetze/{id}/review/gesichert` mit `aar_arch`, Knopf wie jedes PDF |
| LO-16 | Auswertung | 9 | umgesetzt | «Meine Einsätze» zeigt keine Stufen der Anonymisierung: Ein Einsatz ist für Einsatzkräfte entweder … | 9e |
| LO-15 | Auswertung | 9 | umgesetzt | Ist ein Einsatz anonymisiert (jede Stufe ausser «Aufzeichnung löschen»), ist bei nicht freigegebenem … | 9f: anonymisiert und nicht freigegeben ergibt `review.gesperrt`; Zustand «anonymisiert» in der Statistik |
| LO-10 | Auswertung | 9 | umgesetzt | Vorgegebene Fristen der automatischen Anonymisierung (Einsatz/Übung, Tage nach Ende): Anzeige 90/30, … | 9e |
| LO-17 | Auswertung | 9 | offen | Einsatzfeedback für das After Action Review: Wer Reviews erstellt, fordert bei einem beendeten Einsatz … | Teilweise in 9g: Anfordern, Erinnern, Abschliessen, Benachrichtigung und Antworten unter «Meine Einsätze»; Hinweis in der Einsatz-App folgt mit der nativen Einsatzoberfläche. |
| LO-18 | Auswertung | 9 | umgesetzt | Einsatzfeedback konfigurierbar (Auswertung → «After Action Review einrichten»): ein/aus, eigene Fragen mit … | 9g, ADR 0034 |
| LO-19 | Auswertung | 9 | umgesetzt | AAR-Arbeitsplatz: Erfassen und Bearbeiten des Reviews auf einer Vollbildseite mit dem Formular und daneben … | 9g: Formular mit Seitenfenster Feedback und Einsatzlog mit Suche, Einsatzdaten und Replay-Link |
| LO-20 | Auswertung | 9 | umgesetzt | Anonymisierung des Einsatzfeedbacks: «Freitexte entfernen» löscht die Antworten, «Teilnahmen lösen» löst … | 9g |
| LO-21 | Auswertung | 9 | offen | Lagebild (PDF): Die Einsatzleitung erstellt im Register «Leitung» jederzeit einen festen Stand für die … | Teilweise in 9i: `POST /einsaetze/{id}/lagebild/pdf` (Funktion `sitrep`, Leitung), Skizze statt Kartenbild (ADR 0036); ohne native App und Link zur öffentlichen Ansicht (Etappe 10) |
| LO-22 | Auswertung | 9 | umgesetzt | Einsatzarchiv (#250): Wer das Recht «Einsatzarchiv exportieren» hat, exportiert einen beendeten Einsatz in … | 9h: Statistik → «Einsatzarchiv»; ADR 0035. Log, Nachrichten und Review auch bei Quelle «Sicherung» aus dem aktuellen Stand. |
| LO-23 | Auswertung | 9 | umgesetzt | Sicherung vor dem Anonymisieren (#250): Vor der ersten endgültigen Stufe der Anonymisierung (alle ausser … | 9e |
| AR-01 | Auswertung | 9 | umgesetzt | Aufzeichnung beim Start wählbar, Vorauswahl je Einsatztyp im Dialog des Einsatztyps (Standard: nur Übungen) | Feld `Aufzeichnen` beim Start (Vorauswahl `Einsatztyp.Aufzeichnung`), auch bei Systemstart und Planungsstart |
| AR-02 | Auswertung | 9 | umgesetzt | Die Einsatzleitung startet, pausiert, setzt fort und beendet die Aufzeichnung jederzeit; der Zustand ist … | `POST /einsaetze/{id}/aufzeichnung` (start, pause, fortsetzen, stopp) nur für die Einsatzleitung; Zustand im Einsatz, Hinweis in Lagekarte und Einsatzkarte, Zeiträume als `Aufzeichnungsabschnitte`, Einsatzlog |
| AR-03 | Auswertung | 9 | umgesetzt | Aufgezeichnet werden Standortmeldungen, Rettling-Standorte und Helikopter (AG, #73). | Tabelle `Spurpunkte`: Standortmeldungen, Fundorte der Rettlinge und Helikopter über `IAufzeichnungsspur` (je Flugzeug höchstens alle 10 s) |
| AR-04 | Auswertung | 9 | umgesetzt | Replay in der Verwaltung: Karte mit Zeitregler, Abspielen 1–120×, Balken der aufgezeichneten Zeiträume, … | Verwaltung «Aufzeichnungen» (Recht `stats`) mit Replay: Zeitregler, Abspielen 1–120×, Zeiträume, Spurlänge, Ansicht, Grösse, automatischer Ausschnitt, Folgen, Personen nach Spezialrolle, Markierungen, Nachrichten, PLS und Einsatzlog; ohne Suchgebiet |
| AR-05 | Auswertung | 9 | umgesetzt | Aufzeichnung je Einsatz löschbar; Log und übrige Daten bleiben (AG). | `DELETE /verwaltung/aufzeichnungen/{id}` (Recht `purge`) löscht Spuren und Zeiträume, Log und übrige Daten bleiben |
| OE-01 | Oeffentlich | 10 | umgesetzt | Die Einsatzleitung schaltet eine öffentliche Ansicht ohne Login ein und aus; Ausschalten macht den Link … | 10a |
| OE-02 | Oeffentlich | 10 | umgesetzt | Gezeigt werden PLS, Fliessgeschwindigkeit, Suchgebiet, Einsatzkräfte mit Standort, Markierungen & … | 10a |
| OE-03 | Oeffentlich | 10 | umgesetzt | Standardmässig anonym (Spezialrolle bzw. Einrückoption statt Namen) | 10a |
| OE-04 | Oeffentlich | 10 | umgesetzt | Fenster «Ansicht», Zentrieren/Folgen und Auto-Übersicht wie in der Einsatz-App | 10a |
| OE-05 | Oeffentlich | 10 | umgesetzt | Nach dem Einsatzende zeigt der Link nur «beendet»; bei vorbereiteten Übungen vor dem Start eine Warteseite | 10a |
| UE-01 | Vorbereitung | 8 | umgesetzt | Übungen in der Verwaltung vorbereiten: Titel, Aufgebotsmeldung, Übungsleitung, aufgebotene Personen, … | Verwaltung «Übungen» (Recht `ex_plan`), Modul `Planungen` |
| UE-02 | Vorbereitung | 8 | umgesetzt | Elemente: PLS, neuer Rettling, Sichtung, neue externe Einsatzkraft, Entfernen einer externen Einsatzkraft; … | Elemente je Planung (Verwaltung «Übungen»), Vorschau auf der Karte der Übungsleitung; Standort als Koordinaten |
| UE-03 | Vorbereitung | 8 | umgesetzt | Freigabe von Hand oder automatisch nach Minuten ab Start; erst dann sichtbar; Meldung geht als Nachricht … | Seitenfenster «Übung»; automatische Freigabe beim Abfragen (ADR 0026) |
| UE-04 | Vorbereitung | 8 | umgesetzt | Die Übungsleitung hat die Rechte der Einsatzleitung, wird nicht alarmiert und kann zusätzlich teilnehmen | Start auf der Karte «Übungsplan»; Leitung ohne Teilnahme, kein Alarm |
| UE-05 | Vorbereitung | 8 | umgesetzt | Nur Aufgebotene (Einsatzgruppen und Einzelpersonen) werden alarmiert; teilnehmen dürfen alle gemäss EI-17 | Alarm nur an Aufgebotene; Sichtbarkeit gemäss Typ |
| UE-06 | Vorbereitung | 8 | umgesetzt | Gestartete Übungen sind gesperrt, können kopiert und nach dem Ende zurückgesetzt werden; alle … | Sperre, Kopie, Zurücksetzen nach dem Ende (Anmeldungen werden gelöscht) |
| UE-07 | Vorbereitung | 8 | umgesetzt | Übungsplan: Vorbereitete Übungen können mit Beginn, optionalem Ende, Ort und Angaben im Übungsplan … | Karte «Übungsplan» in Übersicht und Einsätzen; Kalender folgt |
| UE-08 | Vorbereitung | 8 | umgesetzt | Anmeldung zu geplanten Übungen: je Übung ein-/ausschaltbar, für alle oder nur für Mitglieder gewählter … | Anmeldung mit Bemerkung, Gruppen, Anmeldeschluss; Namen nur für Übungsleitung und `ex_plan` |
| UE-09 | Vorbereitung | 8 | umgesetzt | Optional werden beim Start die Angemeldeten alarmiert (zusätzlich zum Aufgebot, ohne Auswahl nur sie); … | Zusagen zum Aufgebot; mit «alle» nur die Angemeldeten |
| PW-01 | Kommunikation | 7 | offen | Installierbar als App (Manifest, Service Worker, Symbole für alle Systeme) |  |
| PW-02 | Kommunikation | 7 | offen | Web-Push für Alarme, Nachrichten an einen selbst und das Einsatzende, auch bei geschlossener App; ein/aus … |  |
| PW-03 | Kommunikation | 7 | offen | Keine doppelten Benachrichtigungen zwischen App und Push |  |
| PW-04 | Kommunikation | 7 | offen | Offline: letzter Stand mit Hinweis auf die letzte Verbindung, Start auch ohne Verbindung, Neuladen bei … |  |
| PW-05 | Kommunikation | 7 | offen | Updates gelten sofort (eigene Dateien zuerst übers Netz) |  |
| PW-04 | Kommunikation | 7 | offen | In der nativen App zeigt die Web-App keinen Web-Push und kein «App installieren»; Benachrichtigungen … |  |
| PW-06 | Kommunikation | 7 | offen | Beim Einsatzende werden die Meldungen des Einsatzes (Alarm, Nachrichten, Durchsagen) auf den Geräten … |  |
| VW-01 | Organisation | 2 | umgesetzt | Verwaltung ohne Karte, nach Kategorien gegliedert (Personen, Einsatz, Funktionen, Karte & Daten, … | 11e: Verwaltung nach Kategorien (Personen, Einsatz, Funktionen, Karte & Daten, Auswertung, Übungen, Rechtliches, Dokumente, Konnektivität, System), am Handy als Auswahlliste, jeder Bereich mit eigener Adresse (`Verwaltungsnavigation`) |
| VW-02 | Organisation | 2 | umgesetzt | Neue Einstellungen erscheinen als Unterpunkt einer Kategorie mit eigenem Recht | 11e: Bereiche mit Kategorie und Recht in `Organisation.bereiche`; Rechte serverseitig |
| VW-03 | Organisation | 2 | umgesetzt | Hinweise verschwinden von selbst; nur Rückfragen brauchen einen Klick (AG). | 11e: Erfolgsmeldungen verschwinden nach 5 s (`Aktion`, `ERFOLG_MS`); Fehler bleiben bis zur nächsten Aktion |
| VW-04 | Organisation | 2 | umgesetzt | Navigation der Verwaltung: Kategorien mit Symbol und Anzahl einklappbar, die Kategorie des geöffneten … | 11e: Kategorien mit Symbol und Anzahl einklappbar, Kategorie des offenen Bereichs aufgeklappt, von Hand aufgeklappte im Gerät gemerkt, Kategorien mit einem Bereich als Link, Suche (Enter öffnet den ersten Treffer), Navigation scrollt selbst |
| VW-05 | Organisation | 2 | umgesetzt | Passwort ändern, Abmelden und Impressum stehen in der Kopfzeile der Verwaltung in einem Konto-Menü mit dem … | Kopfzeile mit Namen (Link zum Konto mit Passwort und Zwei-Faktor) und «Abmelden»; Impressum in der Fusszeile (VW-08) |
| VW-06 | Organisation | 4 | offen | Technisches Applikationslog in der Verwaltung (Kategorie «System», eigenes Recht): Ereignisse … | Etappe 2: Log je Organisation mit Filter; Etappe 4: Push-Fehler im Log der Anwendung. Anmeldungen (ohne Mandant), Einsätze und Skriptfehler folgen |
| VW-07 | Organisation | 2 | umgesetzt | Das Applikationslog wird nach einer einstellbaren Frist gelöscht (1–365 Tage, Standard 30); die … | Frist 1–365 Tage (Standard 30), Löschung beim Schreiben höchstens stündlich; Nennung in der Datenschutzerklärung mit Etappe 9 |
| VW-08 | Organisation | 2 | umgesetzt | Kopfzeile der Verwaltung und von «Meine Einsätze» mit Logo und Name der Organisation; Fusszeile mit … | Kopf mit Logo und Name der Organisation, Fusszeile mit Rechtlichem (Impressum, Lizenzen, Datenschutz), Version und «Was ist neu» |
| VW-09 | Organisation | 2 | offen | Einheitliche Gestaltung aller Bereiche (#95): Stammdaten (Einrückoptionen, Spezialrollen, Externe, Feste … |  |
| VW-10 | Organisation | 2 | offen | Deaktivierte Einträge stehen getrennt in einer zugeklappten Gruppe «Deaktiviert (N)», auch bei Externen, … |  |
| VW-11 | Organisation | 2 | offen | Einstellungsformulare haben je Karte genau einen Knopf «Speichern»; nach einer Änderung zeigt die Leiste … |  |
| VW-12 | Organisation | 2 | offen | Zahlenwerte mit Einheit, erlaubtem Bereich und Standard; Fehler beim Laden eines Bereichs erscheinen … |  |
| AI-01 | Assistent | 10 | umgesetzt | Optionaler AI-Assistent über einen externen Anbieter (OpenAI-kompatibel inkl. Mistral, oder Anthropic) … |  10c (ADR 0039); native App offen |
| AI-02 | Assistent | 10 | umgesetzt | Funktionen: Entwürfe für leere Textfelder des After Action Review, Zusammenfassung des Einsatzlogs … |  10c (ADR 0039); native App offen |
| AI-03 | Assistent | 10 | umgesetzt | Feste Aufgaben, optional mit einem zusätzlichen Wunsch, dazu freie Fragen (siehe AI-08); Vorschläge … |  10c (ADR 0039); native App offen |
| AI-04 | Assistent | 10 | umgesetzt | Modi je Funktion: Aus, «Auf Abruf» (Knopf), «Begleitend» (Vorschlag beim Öffnen vorbereitet). Freigabe je … |  10c (ADR 0039); native App offen |
| AI-05 | Assistent | 10 | umgesetzt | Datenschutz je Einsatztyp einstellbar: Namen vor dem Senden durch Bezeichnungen ersetzen (Standard ein), … |  10c (ADR 0039); native App offen |
| AI-06 | Assistent | 10 | umgesetzt | Grenzen und Kontrolle: Wartezeit, Antwortlänge, Anfragen pro Tag gesamt und je Person, Verbindungstest und … |  10c (ADR 0039); native App offen |
| AI-07 | Assistent | 10 | umgesetzt | Die Datenschutzerklärung führt den Anbieter des AI-Assistenten als Empfänger auf, solange der Assistent … |  10c (ADR 0039); native App offen |
| AI-08 | Assistent | 10 | umgesetzt | Freie Fragen: Im Fenster jeder Funktion lassen sich eigene Fragen zu den Daten der Ansicht stellen (mit … |  10c (ADR 0039); native App offen |
| AI-09 | Assistent | 10 | offen | Übungsvorbereitung: Der AI-Assistent schlägt neben Hinweisen konkrete Elemente vor (Art, Bezeichnung, … |  Teilweise in 10c: Hinweise zur Übungsvorbereitung über freie Fragen; konkrete Elemente als Vorschlag (Quelle `plan`) offen |
| RC-01 | Datenschutz | 9 | umgesetzt | Eine Seite «Impressum, Lizenzen & Datenschutz» ist ohne Anmeldung erreichbar, verlinkt bei der Anmeldung, … | `/rechtliches` ohne Anmeldung, Links bei Anmeldung, Konto und Fusszeile der Verwaltung (ADR 0029) |
| RC-02 | Datenschutz | 9 | umgesetzt | Impressum mit den Angaben der betreibenden Organisation und den Verwendungseinschränkungen: kein Ersatz … | Angaben der Organisation und sechs Verwendungseinschränkungen |
| RC-03 | Datenschutz | 9 | umgesetzt | Lizenzen und Nutzungsbedingungen aller verwendeten Bibliotheken, Daten und Dienste mit Quellenangabe; … | Bibliotheken fest im Web, Daten und Dienste über `IDatenquellen` der Module (Karten, Geodaten, Helikopter, Messwerte); LiveKit und Push folgen |
| RC-04 | Datenschutz | 9 | umgesetzt | Datenschutzerklärung nach DSG: bearbeitete Daten, Speicherort, Aufbewahrung und Anonymisierungsfristen … | 9b, Fristen in 9e |
| RC-05 | Datenschutz | 9 | umgesetzt | Die Angaben der Organisation (Name, Adresse, Kontakt, Verantwortliche, Datenschutzkontakt, Hosting, … | Verwaltung «Rechtliches» (Recht `legal`), `GET/PUT /verwaltung/rechtliches`, Applikationslog |
| RC-06 | Datenschutz | 9 | offen | Logo und Name der Organisation sind in der App präsent: Anmeldung, Kopfzeile des Menüs der Einsatz-App, … | Teilweise in 9b: Logo und Name auf der Seite und in der Kopfzeile der Verwaltung; native App und öffentliche Ansicht folgen |
| RC-07 | Datenschutz | 9 | umgesetzt | Datenschutzauszug je Person (Auskunftsbegehren nach DSG): alle zu einer Person gespeicherten Daten lesbar … | Verwaltung «Datenschutz», `POST /verwaltung/datenschutz/personen/{id}/auszug` (PDF, ZIP mit JSON, CSV, GeoJSON, Profilbild, Aufnahmen), Recht `dsar`; allgemeiner Export über `IDatenexport` (ADR 0030) |
| RC-08 | Datenschutz | 9 | umgesetzt | Datenexport der Organisation: alle Daten der App als ZIP (je Tabelle JSON und CSV, optional … | `POST /verwaltung/datenschutz/export` (ZIP je Tabelle JSON und CSV, optional Dateien; PDF-Übersicht), ohne Geheimnisse, Recht `dsar_org`; mit den Tabellen des AAR (9f), ohne die gesicherten PDF |
| RC-09 | Datenschutz | 9 | umgesetzt | Jeder Auszug und Export wird mit Zeitpunkt, erstellender Person, betroffener Person und Format im Verlauf … | Tabelle `Datenschutzauszuege` (höchstens 200), `GET /verwaltung/datenschutz/verlauf`, Applikationslog |
| NT-01 | Native App | 5 | offen | Native Apps für Android und iOS (Flutter), die die Einsatz-App des gewählten Backends nativ zeigen (ohne … | App übernommen (`mobile/`), spricht noch die alte API; Datenschicht `lib/neu` für die neue API |
| NT-02 | Native App | 5 | offen | In der App lassen sich mehrere Backends (Server der Organisationen) hinzufügen, je mit eigener Anmeldung; … |  |
| NT-03 | Native App | 5 | offen | Alarmstufen wie in der Web-App (EI-03): kritisch mit Vollbild und Dauerton (Android als Wecker, auch … |  |
| NT-04 | Native App | 5 | offen | Android: Die App fragt alle aktiven Backends in einem Vordergrunddienst im eingestellten Abstand ab (10–60 … |  |
| NT-05 | Native App | 5 | offen | Optional Push über Firebase Cloud Messaging (Android und iOS), sobald der Server ein Firebase-Dienstkonto … |  |
| NT-06 | Native App | 5 | offen | Anmeldeschlüssel nur im sicheren Speicher des Geräts; jedes Konto spricht nur mit seinem Backend, fremde … |  |
| NT-07 | Native App | 5 | offen | Eine GitHub-Actions-Pipeline baut die fertigen Pakete (Android APK und AAB, iOS IPA), signiert, sofern die … | Pipeline baut APK und IPA ohne Signatur; Signatur, TestFlight und Google Play folgen |
| NT-08 | Native App | 5 | offen | Standortfreigabe, eigener Standort und «Mein Standort» nutzen den Standort des Geräts, sobald die App ihn darf |  |
| NT-09 | Native App | 5 | offen | Im Einsatz teilt die App den Standort auch bei gesperrtem Bildschirm oder geschlossener App, solange man … |  |
| NT-11 | Native App | 5 | offen | Verwaltung, «Meine Einsätze» und Rechtliches öffnen sich in der nativen App in einer WebView, angemeldet … |  |
| NT-12 | Native App | 5 | offen | Das App-Symbol unter iOS füllt die ganze Fläche, ohne blauen Rand |  |
| NT-15 | Native App | 5 | offen | Beim Öffnen zeigt die App das zuletzt verwendete Backend (sonst bei nur einem Konto dieses, sonst die … |  |
| NT-16 | Native App | 5 | offen | Der eigene Standort (blauer Punkt) steht auch ohne Einsatz auf der Karte (#172). Bereiche und Linien … |  |
| NT-17 | Native App | 5 | offen | Pegel & Abfluss auch in der nativen App: Messstationen auf der Karte (Kategorie im Fenster «Ansicht»), … |  |
| NT-18 | Native App | 5 | offen | Parallele Einsätze auch in der nativen App, wie EI-34 bis EI-37: Karte «Laufende Einsätze» im Menü (Wahl … |  |
| NT-19 | Native App | 5 | offen | Öffnet man die App über eine Meldung zum Einsatz, zeigt die Karte das Einsatzgebiet mit Kacheln, auch wenn … |  |
| NT-13 | Native App | 5 | offen | Jedem Backend lässt sich auf dem Gerät eine eigene Bezeichnung geben (beim Hinzufügen oder über … |  |
| NT-14 | Native App | 5 | offen | Den Ton kritischer Alarme wählt man in der nativen App im Profil (Karte «Alarmierung») je Backend und … |  |
| NT-10 | Native App | 5 | offen | Die Einsatz-App ist in der nativen App ganz nativ gebaut, ohne WebView (Feedback zu #108): Karte mit … |  |
| NT-20 | Native App | 5 | offen | Vorhersage der Fliessgeschwindigkeit auch in der nativen App: Diagramm und Kennzahlen im Menü, Abschnitte … |  |
| PA-01 | Umwelt | 6 | umgesetzt | Abfluss, Pegel, Wassertemperatur und Gefahrenstufe der Messstationen des BAFU (offene Daten), über den … |  |
| PA-02 | Umwelt | 6 | umgesetzt | Zu Beginn eines Einsatzes (sobald ein PLS bekannt ist) und am Einsatzende werden die Werte der nächsten … |  |
| PA-03 | Umwelt | 6 | umgesetzt | Die erfassten Werte sind danach sichtbar: im Einsatzlog (Verwaltung, «Meine Einsätze», After Action … |  |
| PA-04 | Umwelt | 6 | umgesetzt | Jede Person definiert im Profil persönliche Messstationen (Suche nach Ort, Gewässer oder Nummer, … |  |
| PA-05 | Umwelt | 6 | umgesetzt | In der Verwaltung einstellbar: Umkreis um jeden PLS, Anzahl Stationen je PLS, Seen ja/nein; Stand des … |  |
| PA-06 | Umwelt | 6 | umgesetzt | Je Station die Gefahrenstufe (1–5, aus den Schwellen des BAFU) und die Einordnung (sehr tief … sehr hoch); … |  |
| PA-07 | Umwelt | 6 | umgesetzt | Zwei Datenquellen, je in der Verwaltung ein- und ausschaltbar, mit Lizenz, Hinweis, Stand und Test: die … |  |
| PA-08 | Umwelt | 6 | umgesetzt | Kartenknopf «Messstationen» rechts unten (Schnellzugriff): Seitenfenster mit denselben Stationen wie im … |  |
| PA-09 | Umwelt | 6 | offen | Vorhersage der Fliessgeschwindigkeit an der massgebenden Station des Einsatzes: Kennlinie v(Q) je Station … |  |
| PA-10 | Umwelt | 6 | offen | Relevante Veränderungen (Abweichung vom eingestellten Wert innerhalb des Horizonts, Anstieg des Abflusses, … |  |
| PA-11 | Umwelt | 6 | offen | Abschnitte je Gewässer (Stau, Schwellen, Engstelle, frei) mit eigener Geschwindigkeit; auf der Karte als … |  |
| PA-13 | Umwelt | 6 | offen | Vorschlag der Abschnitte je Gewässer lückenlos über alle Stationen mit Flussvermessung (oberste bis … |  |
| PA-15 | Umwelt | 6 | offen | Fliessgeschwindigkeit aus den Messstationen (Feedback zu PR #257): Gibt es beim PLS eine Station mit … |  |
| PA-14 | Umwelt | 6 | offen | Geschwindigkeit je Abschnitt im Suchgebiet: Ohne Station mit Kennlinie bzw. von Hand ist die eingegebene … |  |
| PA-16 | Umwelt | 6 | offen | Einsatzkarte: Schalter «Ganzer Flusslauf» im Fenster «Ansicht» zeigt alle Abschnitte der Gewässer beim … |  |
| PA-17 | Umwelt | 6 | offen | Weitere Flussläufe je Gewässer (z. B. Kanal neben dem alten Lauf, Restwasserstrecke): in der Verwaltung … |  |
| PA-12 | Umwelt | 6 | offen | Verwaltung → «Pegel & Abfluss»: Kennlinien je Station berechnen, prüfen und von Hand übersteuern … |  |
| PA-18 | Umwelt | 6 | umgesetzt | Warnung bei steigendem Pegel oder Abfluss im Einsatz (#246): Während eines Einsatzes überwacht die App die … | Server prüft beim Abruf der Messstationen (solange eine Lagekarte des Einsatzes offen ist, alle 2½ min), höchstens alle 5 min; Meldung mit Stufe «Hoch». Native App folgt mit den NT-Punkten. |
| PA-19 | Umwelt | 6 | umgesetzt | Einstellungen der Warnung in der Verwaltung («Pegel & Abfluss»): ein/aus, Anstieg des Abflusses in %, … | Verwaltung → Sicherheit und Umwelt → Pegel und Abfluss. |
| PA-20 | Umwelt | 6 | umgesetzt | Schwallbetriebe: Feste Standorte mit einer Eigenschaft der Wirkung «Schwallbetrieb» (z. B. Kraftwerke mit … | Vorgabe-Eigenschaft beim ersten Öffnen der festen Standorte in der Verwaltung. Native App folgt mit den NT-Punkten. |
| EM-01 | Kommunikation | 7 | umgesetzt | Ein Einsatz kann über eine eingehende E-Mail gestartet werden; je Einsatztyp ein- und ausschaltbar | Regel je Einsatztyp, Verwaltung «Konnektivität» |
| EM-02 | Kommunikation | 7 | umgesetzt | Je Einsatztyp sind Schlüsselwörter definierbar; eine E-Mail startet den ersten Einsatztyp (Reihenfolge der … | Reihenfolge der Einsatztypen, optional auch im Text |
| EM-03 | Kommunikation | 7 | umgesetzt | Nur E-Mails von je Einsatztyp erlaubten Absendern (Adressen oder Domains, Domains inklusive Subdomains) … | Adressen und Domains inkl. Subdomains, optional nur bestätigt (SPF/DKIM/DMARC) |
| EM-04 | Kommunikation | 7 | umgesetzt | Gestartet wird ohne Person (im Log «System», mit Absender) mit Alarmstufe, Aufzeichnung und Helikoptern … | Start ohne Person über `IEinsatzZugriff` |
| EM-05 | Kommunikation | 7 | umgesetzt | Koordinaten in der E-Mail (LV95, LV03, WGS84 dezimal, auch in Kartenlinks) werden optional zum PLS | LV95, LV03, WGS84, Kartenlinks |
| EM-06 | Kommunikation | 7 | umgesetzt | Läuft bereits ein Einsatz desselben Einsatztyps, startet keiner; die E-Mail wird in seinem Log vermerkt … | Vermerk im Einsatzlog (`mail`) |
| EM-07 | Kommunikation | 7 | umgesetzt | Eingang über ein IMAP-Postfach (SSL/TLS, STARTTLS), abgerufen bei Anfragen offener Apps in einstellbarem … | IMAP (MailKit), Webhook und Cron mit Schlüssel (ADR 0022) |
| EM-08 | Kommunikation | 7 | umgesetzt | Alle Einstellungen in der Verwaltung unter der neuen Kategorie «Konnektivität» (eigenes Recht … | Recht `cfg_conn`, Verlauf und Prüfen ohne Alarm |
| VS-01 | Plattform | 1 | umgesetzt | Web-App, Server und native App haben eine gemeinsame Versionsnummer MAJOR.MINOR.PATCH, vor dem … | Datei `VERSION` als Quelle für Server, Web und App (`--build-name`); Etappe 11a |
| VS-02 | Plattform | 1 | umgesetzt | Releases sind im Quellcode als Tag vX.Y.Z auf main markiert und als GitHub-Release mit Release Notes … | Workflow «Release» (`release.yml`, `tools/release/release.py`): Tag `vX.Y.Z`, GitHub-Release, `aenderungen.json` |
| VS-03 | Plattform | 1 | umgesetzt | Test- und Entwicklungssysteme zeigen zwischen zwei Releases den Abstand zum letzten Release und den Commit … | Deployment setzt `Abstand.Commit` als Build-Zusatz; Anzeige «Stand» nur angemeldet ausserhalb Produktion |
| VS-04 | Plattform | 1 | umgesetzt | Die Release-Version ist auch ohne Anmeldung sichtbar (Anmeldung, Seite «Impressum, Lizenzen & … | Versionszeile auf Anmeldung, Rechtliches, Konto und in der Verwaltung |
| VS-05 | Plattform | 1 | umgesetzt | «Was ist neu»: Nach einem Update zeigen Web-App, Verwaltung und native App einmal die Änderungen seit der … | «Was ist neu» im Web einmal je neue Version (`aenderungen.json`); native App mit Etappe 11 App |
| VS-06 | Plattform | 1 | umgesetzt | Läuft auf dem Server inzwischen eine neuere Fassung als die geladene Seite, erscheint der Hinweis «Neue … | Hinweis «Neue Version verfügbar» über die Kennung der Systeminfo (alle 5 min und beim Zurückkehren) |
| VS-07 | Plattform | 1 | umgesetzt | Die native App meldet ihre Version dem Server; die Verwaltung (System → «Versionen», eigenes Recht) zeigt … | Verwaltung «Versionen» (Recht `versions`) mit Geräten und gemeldeten App-Versionen; Meldung der Version bei der Anmeldung |
| VS-08 | Plattform | 1 | offen | In der Verwaltung lässt sich eine Mindestversion der App festlegen. Ältere Apps zeigen nur den Hinweis … |  |
| VS-09 | Plattform | 1 | umgesetzt | Jedes Deployment einer neuen Version steht im Applikationslog («Version a → b») | Fälligkeit `Versionswechsel` je Mandant schreibt «Version a → b» ins Applikationslog |
| VS-10 | Plattform | 1 | umgesetzt | Android- und iOS-App desselben Pipeline-Laufs haben dieselbe Build-Nummer; sie steigt mit jedem Lauf um 1 … | `mobile.yml`: Build-Nummer `github.run_number` für Android und iOS |
| VS-11 | Plattform | 1 | umgesetzt | Ohne Anmeldung lässt sich der ausgelieferte Code-Stand nicht nachschlagen: Die Kennung, an der die Seiten … | Systeminfo ohne Anmeldung nur mit Kennung (Hash), Stand und Commit nur angemeldet |
| DM-01 | Oeffentlich | 10 | umgesetzt | Einsatzkräfte können die Einsatz-App in einem Demo-Modus kennenlernen, isoliert von echten Einsätzen und … | 10b: Demo-Server im Browser (ADR 0038) |
| DM-02 | Oeffentlich | 10 | offen | Der Demo-Modus ist ohne Anmeldung (Link bei der Anmeldung) und angemeldet (Profil, Karte «Demo-Modus», in … | Teilweise in 10b: Web ohne Anmeldung (Link bei der Anmeldung) und angemeldet (Konto, Karte «Demo-Modus», neuer Tab); native App offen |
| DM-03 | Oeffentlich | 10 | umgesetzt | Der Demo-Modus läuft vollständig im Browser bzw. in der App und sendet nichts an den Server (gelesen … | 10b |
| DM-04 | Oeffentlich | 10 | offen | Zwei Varianten: mit Beispieldaten (ein laufender, fiktiver Einsatz an der Reuss in Luzern mit PLS, … | Teilweise in 10b: Beispiel mit PLS, Rettling, Markierungen, Externer und festen Standorten; Messstationen und Fahrzeuge fehlen |
| DM-05 | Oeffentlich | 10 | umgesetzt | Eingaben anderer Personen werden simuliert und lassen sich ausschalten: Im Beispiel nehmen Einsatzkräfte … | 10b |
| DM-06 | Oeffentlich | 10 | umgesetzt | Die Demo ist dauernd gekennzeichnet («DEMO»); darüber lassen sich die Simulation und die Rechte der … | 10b |
| DM-07 | Oeffentlich | 10 | umgesetzt | Der Alarm des Beispieleinsatzes erscheint mit Alarmstufe «Hoch» (Vollbild bzw. rote Meldung, einmaliger … | 10b |
| DM-08 | Oeffentlich | 10 | offen | Startet man angemeldet ein Demo «ohne Daten», übernimmt es als Vorgaben alle aktiven festen Standorte der … | 10b: Start ohne Daten noch ohne Vorgaben der Organisation |
| FK-01 | Kommunikation | 7 | umgesetzt | Im laufenden Einsatz sprechen Teilnehmende per Sprechtaste auf einem Kanal (gedrückt halten = sprechen, … | Sprechtaste im Fenster «Funk» |
| FK-02 | Kommunikation | 7 | umgesetzt | Kanäle sind in der Verwaltung frei definierbar: Name, Reihenfolge, wer hört und wer spricht (alle … | Zielgruppen: alle, Einsatzleitung, Spezialrollen, Einrückoptionen |
| FK-03 | Kommunikation | 7 | umgesetzt | Sprechen dürfen je Spezialrolle (Verwaltung) bzw. Personen ohne Spezialrolle gemäss Einstellung; … | `sprechenOhneRolle` |
| FK-04 | Kommunikation | 7 | umgesetzt | Live-Konferenz je Kanal in Echtzeit über einen eigenen Medienserver (LiveKit), je Einsatztyp ein- und … | LiveKit-Token aus der API, ein/aus je Einsatztyp |
| FK-13 | Kommunikation | 7 | offen | Das Funk-Fenster trennt «Live-Konferenz» (Standard, sofern eingerichtet) und «Durchsagen», je mit eigener … | Konferenz und Durchsagen getrennt im Fenster; Tasten auf der Karte folgen |
| FK-14 | Kommunikation | 7 | umgesetzt | Die Einsatzleitung kann Personen und Externe in der Konferenz eines Kanals stumm schalten und die … | Stummschaltung bleibt bis zur Aufhebung, Einsatzlog |
| FK-15 | Kommunikation | 7 | umgesetzt | Beim Beitreten und Verlassen der Konferenz (eigenes und das der anderen) ertönt ein kurzer, leiser Ton: … | Web Audio, hoher Ton beim Beitritt, tiefer beim Verlassen |
| FK-16 | Kommunikation | 7 | offen | Ist die Konferenz eingerichtet, steht auf der Karte über den Sprechtasten ein Knopf, mit dem man der … | Beitritt im Fenster «Funk»; Knopf auf der Karte folgt |
| FK-17 | Kommunikation | 7 | umgesetzt | Durchsagen lassen sich in der Verwaltung ausschalten, gesamt und je Einsatztyp. Ohne Durchsagen gibt es … | gesamt und je Einsatztyp |
| FK-18 | Kommunikation | 7 | offen | In der Konferenz lässt sich das Mikrofon auch ohne Sprechtaste öffnen und wieder stumm schalten, im … | nur Sprechtaste; offenes Mikrofon folgt |
| FK-05 | Kommunikation | 7 | offen | Wer nicht in der Konferenz ist, erhält dieselben Beiträge als Durchsagen; mit «Mithören» (Vorgabe der … | Einstellung «Mithören» vorhanden; automatisches Abspielen folgt |
| FK-06 | Kommunikation | 7 | umgesetzt | Ohne Verbindung aufgenommene Durchsagen werden nachgesendet, sobald die Verbindung zurück ist, und mit … | Warteschlange in der Web-App, Aufnahme- und Sendezeitpunkt |
| FK-07 | Kommunikation | 7 | umgesetzt | Durchsagen stehen mit Kanal, Dauer und Transkript im Einsatzlog (live, Verwaltung, «Meine Einsätze», … | Einsatzlog mit Kanal und Dauer; Replay und anonymisierte Ansicht mit Etappe 9 |
| FK-08 | Kommunikation | 7 | umgesetzt | Transkription je Einsatztyp ein- und ausschaltbar, über einen Dienst mit OpenAI-kompatibler Schnittstelle … | OpenAI-kompatibel, mit Verbindungstest |
| FK-09 | Kommunikation | 7 | umgesetzt | Aufbewahrung je Einsatztyp: Aufnahme und Transkript, nur Transkript (Aufnahme nach dem Einsatzende … | Aufbewahrung beim Einsatzende |
| FK-10 | Kommunikation | 7 | umgesetzt | Die Einsatzleitung erstellt je Organisation einen Link für Externe (Kanal, nur hören oder hören und … | Link mit QR-Code, Gastseite `/gast/funk/<mandant>/<token>` |
| FK-11 | Kommunikation | 7 | umgesetzt | Verwaltung → Konnektivität → «Funk & Konferenz» (Recht «Konnektivität einstellen»): Medienserver mit … | Verwaltung «Konnektivität» |
| FK-12 | Kommunikation | 7 | offen | Funk auch in der nativen App: Kartenknopf und Seitenfenster «Funk», Sprechtaste auf der Karte, Mithören, … | native Oberfläche folgt; Server bereit |
| FZ-01 | Mittel | 6 | offen | Fahrzeuge mit einem BLE-Beacon (iBeacon: UUID, Major, Minor) erscheinen auf der Karte. Den Standort … |  |
| FZ-02 | Mittel | 6 | offen | Fahrzeugarten frei konfigurierbar (Name, Symbol, Reihenfolge, aktiv): nimmt Personen auf ja/nein, welche … |  |
| FZ-03 | Mittel | 6 | offen | Fahrzeuge erfassen in der Verwaltung (Karte & Daten → «Fahrzeuge»): Name, Beschreibung, Art, Kürzel, … |  |
| FZ-04 | Mittel | 6 | offen | Im Einsatz meldet die App die Beacons mit der normalen Standortmeldung, solange man teilnimmt und den … |  |
| FZ-05 | Mittel | 6 | offen | Ausserhalb von Einsätzen nur reduziert und freiwillig: Die Verwaltung erlaubt es, jede Person schaltet es … |  |
| FZ-06 | Mittel | 6 | offen | Akku: Ausserhalb von Einsätzen sucht das Betriebssystem die Beacons selbst (Android: Scan mit … |  |
| FZ-07 | Mittel | 6 | offen | Wer Fahrzeuge sieht, ist konfigurierbar: im Einsatz alle, Teilnehmende, nur die Einsatzleitung oder … |  |
| FZ-08 | Mittel | 6 | offen | Verbund: Ein Fahrzeug kann auf ein anderes verladen bzw. an eines angehängt sein (gemäss den Arten und … |  |
| FZ-09 | Mittel | 6 | offen | Personen im Fahrzeug: Sieht das Gerät ein Beacon stark genug, gilt die Person als «im Fahrzeug X» (nur … |  |
| FZ-10 | Mittel | 6 | offen | Einsatzlog: Fahrzeug gesehen, verladen/abgeladen bzw. angehängt/abgehängt (automatisch oder mit Person), … |  |
| FZ-11 | Mittel | 6 | offen | Anzeige: Kategorie «Fahrzeuge» im Fenster «Ansicht», Gruppe «Fahrzeuge» im Fenster «Einsatzkräfte» … |  |
| FZ-12 | Mittel | 6 | offen | «Beacon einlernen» in der nativen App (Recht «Karte & Daten einstellen»): Beacons in der Nähe mit … |  |
| FZ-13 | Mittel | 6 | offen | Der Demo-Modus zeigt fiktive Fahrzeuge (Bus mit Anhänger und Boot, Kommandofahrzeug): Sie fahren mit den … |  |
| FZ-14 | Mittel | 6 | offen | «Fahrzeuge jetzt scannen» in der nativen App (Fenster «Einsatzkräfte» unter «Fahrzeuge» und Profil, Karte … |  |
| FZ-15 | Mittel | 6 | offen | Batteriestand der Beacons (#224): Beacons von DX-Smart mit eingeschaltetem Frame «Device Info» senden … |  |
| AU-01 | Organisation | 2 | umgesetzt | Die Verwaltung richtet Fähigkeiten ein (Name, Kategorie, Beschreibung, Reihenfolge): Gültigkeit … | |
| AU-02 | Organisation | 2 | umgesetzt | Je Person wird die Ausbildung bzw. Auffrischung mit Datum und optionaler Bemerkung erfasst; es gilt der … | |
| AU-03 | Organisation | 2 | umgesetzt | Stand je Fähigkeit: gültig (mit Ablaufdatum), läuft bald ab (innerhalb der Vorwarnung), abgelaufen, fehlt … | |
| AU-04 | Organisation | 5 | offen | Jede Person sieht ihre Ausbildungen im Profil der Einsatz-App (Web und nativ) und erhält im Menü ohne … | Etappe 2: Ausbildungen in der Übersicht der Organisation (Web); Hinweis im Menü der Einsatz-App und nativ mit Etappe 5 |
| AU-05 | Organisation | 2 | umgesetzt | Verwaltung → Personen → «Ausbildung» (Recht «Ausbildung verwalten»): Übersicht Personen × Fähigkeiten mit … | |
| BA-01 | Plattform | 1 | umgesetzt | Eine Bedienungsanleitung für Einsatzkräfte, Einsatzleitung, Übungsleitung und Verwaltung steht ohne … | Bereich «Hilfe» (`/hilfe/:kapitel`) mit zehn Kapiteln, ohne Anmeldung erreichbar |
| BA-02 | Plattform | 1 | umgesetzt | Die Kapitel sind Markdown-Dateien (hilfe/*.md) mit Bildschirmfotos aus dem Demo-Modus; die Fotos entstehen … | Kapitel in `web/public/hilfe/de/*.md`, Bildschirmfotos aus dem Demo-Modus mit `tools/hilfe/aufnahmen.mjs` |
| BA-03 | Plattform | 1 | umgesetzt | Kontextbezogene Links: Knopf «?» in der Kopfzeile des Menüs (je nach Register bzw. ohne Einsatz), in den … | «?» in der Kopfzeile je Bereich (`hilfeZiel`), Link im Menü der Lagekarte und bei der Anmeldung; nativ mit der App |
| BA-04 | Plattform | 1 | umgesetzt | Die Anleitung wird bei jeder Änderung der Bedienung nachgeführt (Text und, wo nötig, Bildschirmfotos) | Regel in ENTWICKLUNG.md; Aufnahmen neu erzeugen nach sichtbaren Änderungen |
| PO-01 | Foederation | 10 | umgesetzt | Organisationen mit je eigener Installation (eigene Adresse, eigener Server, eigene Datenbank) schliessen … |  10d-1 (ADR 0040) |
| PO-02 | Foederation | 10 | umgesetzt | Die Server sprechen direkt miteinander, jede Anfrage ist mit dem gemeinsamen Schlüssel signiert … |  10d-1 (ADR 0040) |
| PO-03 | Foederation | 10 | umgesetzt | Jede Seite legt selbst fest, was der Partner bei ihr darf: welche Einsatzgruppen er aufbieten darf (alle … |  10d-1 Freigaben, 10d-2 Anwendung beim Aufgebot (ADR 0040) |
| PO-04 | Foederation | 10 | umgesetzt | Wer alle Einsatzgruppen aufbieten darf, bietet beim Start und beim Nachbieten auch freigegebene Gruppen … |  10d-2 (ADR 0040) |
| PO-05 | Foederation | 10 | umgesetzt | Der Partner erhält auf seinem Server einen eigenen, verknüpften Einsatz mit seinen Einstellungen, … |  10d-2 (ADR 0040) |
| PO-06 | Foederation | 10 | offen | Im verknüpften Einsatz sieht jede Organisation die Lage der übrigen auf der Karte (PLS, Markierungen, … | Teilweise in 10d-3: PLS, Markierungen, Einsatzkräfte, Externe und feste Standorte je Organisation als eigene Ebene; Fahrzeuge folgen mit FZ-01 |
| PO-07 | Foederation | 10 | offen | Die Fenster «Einsatzkräfte» und «Markierungen» zeigen je Partnerorganisation eine eigene, … | Teilweise in 10d-3: Fenster «Partnerorganisationen» mit Einsatzkräften und Externen je Organisation und «Zeigen»; Folgen und Anrufen kommen mit EK-03 und EK-10 |
| PO-08 | Foederation | 10 | umgesetzt | Rettlinge sind gemeinsam: Erfassen, Bearbeiten, Fundort, «gerettet» und Entfernen gelten sofort in allen … |  |
| PO-09 | Foederation | 10 | umgesetzt | Gemeinsamer Kanal (alle Beteiligten mit Funktion «Nachrichten», ohne Benachrichtigung, im Einsatzlog jeder … |  10d-2 Kanal und Ende, 10d-4 gemeinsame Konferenz (ADR 0040) |
| PO-10 | Foederation | 10 | umgesetzt | Gemeinsame Übungen: Eine vorbereitete Übung bietet Einsatzgruppen von Partnern auf und trägt Personen der … |  10d-4 (ADR 0040) |
| PO-11 | Foederation | 10 | offen | Die native App zeigt gemeinsame Einsätze wie die Web-App (Karte «Gemeinsamer Einsatz», Lage, Listen, … |  |
| PO-12 | Foederation | 10 | umgesetzt | Datenschutzerklärung nennt die eingetragenen Partner mit Host als Empfänger; Export der Organisation und … |  10d-1 Rechtliches, 10d-2 Verbund und Kanal in Export und Auszug, Löschen mit dem Einsatz (ADR 0040) |
| PO-13 | Foederation | 10 | umgesetzt | Signierte Anfragen zwischen Partnern gelten nur einmal (Einmalwert) und nur 2 Minuten; eine abgefangene … |  10d-1 (ADR 0040) |
| DO-01 | Dokumente | 8 | offen | Eine Ablage je Organisation für Unterlagen (Einsatzpläne, Checklisten, Merkblätter, Reglemente) mit … | Seite «Dokumente» im Web für alle Mitglieder; Kartenknopf in der Einsatz-App und native App (DO-13) folgen |
| DO-02 | Dokumente | 8 | offen | Drei Arten von Einträgen: Datei mit Versionen (frühere wiederherstellbar, Anzahl einstellbar), Seite (Text … | Datei mit Versionen, Seite und Link umgesetzt; Seiten als Text, Markdown mit Bildern folgt |
| DO-03 | Dokumente | 8 | umgesetzt | Lesen je Ordner für alle Angemeldeten oder nur für bestimmte Einsatzgruppen bzw. Benutzerrollen; … | Lesen, Redaktion und Vorschlagen je Ordner (Gruppen, Benutzerrollen), Prüfung im Server |
| DO-04 | Dokumente | 8 | offen | Einträge lassen sich Einsatztypen («Für diesen Einsatz») und festen Standorten zuordnen; im Popup bzw. … | Zuordnung im Server gespeichert; Auswahl im Formular und Anzeige bei Standort und Einsatz folgen |
| DO-05 | Dokumente | 8 | umgesetzt | Suche über Titel, Beschreibung, Schlagwörter, Text der Seiten und Text der PDFs (beim Hochladen … | Volltext mit PdfPig beim Hochladen, Fundstelle und Seite (ADR 0023) |
| DO-06 | Dokumente | 8 | offen | Lesebestätigung je Eintrag: von allen Lesenden, nur von bestimmten Einsatzgruppen/Benutzerrollen oder … | Alle oder Gruppen, Frist mit Erinnerung, neue Version (wahlweise nur wesentlich), Übersicht mit «Erinnern»; Fähigkeit, später Hinzukommende und CSV folgen |
| DO-07 | Dokumente | 8 | umgesetzt | Einsatzkräfte schlagen der Redaktion neue Einträge, neue Versionen oder Hinweise vor (höchstens 10 offene … | Vorschläge mit Datei, Eingang mit Übernehmen, Ablehnen (mit Begründung), Erledigt; Push an beide Seiten |
| DO-08 | Dokumente | 8 | offen | Favoriten je Person; Favoriten und von der Redaktion bestimmte Einträge werden auf dem Gerät offline … | Favoriten umgesetzt; Offline-Speicher auf dem Gerät folgt |
| DO-09 | Dokumente | 8 | offen | Abschnitte des Fensters «Dokumente» (Lesebestätigung offen, Favoriten, An Standorten im Einsatzgebiet, Für … | Abschnitte als Vorgabe ein/aus und sortiert; je Einsatztyp und Ordnung je Person folgen |
| DO-10 | Dokumente | 8 | umgesetzt | Erlaubte Dateitypen aus einem Katalog ein-/ausschaltbar plus freie Endungen (nur zum Herunterladen); … | Katalog, freie Endungen, Inhaltsprüfung, Grössen (höchstens 100 MB je Datei) |
| DO-11 | Dokumente | 8 | offen | Die Einsatzleitung gibt einzelne Einträge (wahlweise nur aus «mit Externen teilbaren» Ordnern) an Externe … | Eigener Link je Dokument mit Rücknahme, Abrufen je Stunde und Einsatzlog; Freigabe auf der Gastseite des Funks folgt |
| DO-12 | Dokumente | 8 | offen | Datenschutzauszug, Export der Organisation, endgültiges Löschen, Applikationslog und Datenschutzerklärung … | Funktion `docs` je Einsatztyp schaltbar; Datenschutzauszug, Export und Löschen mit Etappe 9, Demo mit Etappe 10 |
| DO-13 | Dokumente | 8 | offen | Native App: dieselbe Ablage mit Suche, Favoriten, Lesebestätigung, Vorschlägen (ohne Datei) und … | Native App folgt; API bereit |
| DO-14 | Dokumente | 8 | offen | Verwaltung der Ablage mit Ordnerbaum (Anzahl Einträge, eingeschränkte Ordner gekennzeichnet, «Alle … | Ordnerbaum mit Zahl der Einträge und Personen, Zugriffe, Reihenfolge; Ziehen, Mehrfach-Upload und «Überprüfung fällig» folgen |
| ML-01 | Plattform | 1 | offen | Web-App, Verwaltung, öffentliche Ansicht, Funk-Gastseite, Dokumentseite, Rechtliches, Bedienungsanleitung … |  |
| ML-02 | Plattform | 2 | umgesetzt | Jede Person wählt ihre Sprache (bei der Anmeldung, im Profil, im Konto-Menü der Verwaltung, in den … | Wahl im Profil, gilt für das Konto; in der nativen App mit Etappe 5 |
| ML-03 | Plattform | 2 | umgesetzt | Die Organisation legt eine Vorgabesprache fest (Verwaltung → Funktionen → «Sprache») | Verwaltung → Einstellungen |
| ML-04 | Plattform | 1 | offen | Push-Meldungen (Alarm, Nachrichten, Einsatzende, Durchsagen, Dokumente, Feedback, Testalarm) kommen in der … |  |
| ML-05 | Plattform | 1 | offen | Datum und Zahlen erscheinen im Format der gewählten Sprache; der AI-Assistent antwortet in der Sprache der … |  |
| ML-06 | Plattform | 1 | umgesetzt | Übersetzt werden die Texte der App; Eingaben der Organisation (Einsatztypen, Rollen, Meldungen, Dokumente … | Rückfall auf Deutsch (Transloco `fallbackLang`); Eingaben der Organisation werden nicht übersetzt |
| ML-07 | Plattform | 1 | umgesetzt | Kapitel der Bedienungsanleitung können je Sprache übersetzt vorliegen; fehlt ein Kapitel, erscheint das … | Kapitel je Sprache unter `hilfe/<sprache>/`, sonst das deutsche mit Hinweis |
| SO-01 | Sicherheit | 6 | umgesetzt | Wer an einem Einsatz teilnimmt, kann über den Kartenknopf «SOS» einen Notruf auslösen: langes Drücken … | Web; native App offen |
| SO-02 | Sicherheit | 6 | umgesetzt | Der Notruf alarmiert kritisch (Push x:<id>, Vollbild in der App) je nach Einstellung die Einsatzleitung … | Web; native App offen |
| SO-03 | Sicherheit | 6 | umgesetzt | Laufende Notrufe stehen bei allen Teilnehmenden als rote Leiste oben und als blinkender Marker auf der … | Web; native App offen |
| SO-04 | Sicherheit | 6 | umgesetzt | Die auslösende Person sieht, wer quittiert hat. Beenden können sie selbst und die Einsatzleitung; … | Web; native App offen |
| SO-05 | Sicherheit | 6 | offen | Auslösen, Quittieren und Beenden stehen im Einsatzlog; das Replay zeigt laufende Notrufe an der Person | teilweise: Einsatzlog; Replay mit Etappe 9 |
| SO-06 | Sicherheit | 6 | umgesetzt | Funktion «Notruf (SOS)» je Einsatztyp ein-/ausschaltbar; Empfänger, Umkreis, Dauer des Drückens, Countdown … | Web; native App offen |
| SO-07 | Sicherheit | 6 | offen | Im Demo-Modus löst eine simulierte Einsatzkraft im Beispiel einen Notruf aus, die Einsatzleitung quittiert … | Demo-Modus mit Etappe 10 |
| KZ-01 | Vorbereitung | 8 | umgesetzt | Die Verwaltung legt Einsatzkonzepte an: vorbereitete Lagen für einen Gewässerabschnitt mit Bezeichnung, … | Modul `Konzepte`, Verwaltung «Einsatzkonzepte» (Recht `concepts`) mit Liste, Reihenfolge, Kopie und Aktivierung |
| KZ-02 | Vorbereitung | 8 | umgesetzt | Der Geltungsbereich ist ein Bereich auf der Karte oder ein Abschnitt entlang des Gewässers von A bis B … | Bereich per Klick oder Koordinaten; Abschnitt A–B im Browser über das Gewässernetz berechnet, Puffer 10–2000 m |
| KZ-03 | Vorbereitung | 8 | offen | Elemente: Posten (Symbol, Spezialrolle als Auftrag, Zuteilung an Personen und Einsatzgruppen, optional … | Umgesetzt: Posten (Symbol, Auftrag, Spezialrolle setzen, Zuteilung, Fahrzeug), Markierung, Bereich, Linie, Externe (auch aus Vorlage), Nachricht, Nachbieten, «vorausgewählt». Offen: Dokumente, Flusssperre, Funkkanäle, Helikopter, Aufzeichnung |
| KZ-04 | Vorbereitung | 8 | umgesetzt | Liegt ein PLS (des Einsatzes oder eines Rettlings) im Geltungsbereich, gilt das Verhalten des Konzepts … | Prüfung beim Abfragen (`GET /einsaetze/{id}/konzepte`), Verhalten je Konzept und Typ, Standard «Nur von Hand» bei Typen mit Planungen, ein Datensatz je Einsatz und Konzept |
| KZ-05 | Vorbereitung | 8 | umgesetzt | Die Einsatzleitung lädt ein Konzept von Hand (Register «Leitung», Hinweis auf der Karte): Vorschau … | Fenster «Einsatzkonzepte» und Hinweis auf der Lagekarte, Vorschau gestrichelt, Auswahl der Elemente |
| KZ-06 | Vorbereitung | 8 | umgesetzt | Geladene Elemente sind gewöhnliche Markierungen, Bereiche, Linien und Externe des Einsatzes (Log, Replay, … | Markierungen mit Herkunft; Konzeptname und «besetzt durch» (Spezialrolle im Umkreis von 150 m) in der Auswahl der Markierung statt eigener Gruppe |
| KZ-07 | Vorbereitung | 8 | umgesetzt | Nachrichten, Zuteilungen der Posten und Nachbieten löst immer eine Person aus: beim automatischen Laden … | Offene Elemente auslösen oder verwerfen; Aufträge als Nachricht, auch nach späterer Annahme |
| KZ-08 | Vorbereitung | 8 | umgesetzt | Anschlusskonzepte: erreicht das Suchgebiet den Geltungsbereich eines weiteren Konzepts, schlägt die App es … | Die Karte der Einsatzleitung prüft das Suchgebiet und meldet `POST …/anschluss`; je Typ abschaltbar |
| KZ-09 | Vorbereitung | 8 | umgesetzt | Die Einsatzleitung entfernt ein geladenes Konzept; seine Markierungen, Bereiche, Linien und Externen … |  |
| KZ-10 | Vorbereitung | 8 | umgesetzt | «Aus Einsatz übernehmen» macht aus der Lage eines Einsatzes oder einer Übung einen Entwurf; geladene … | «Aus Einsatz übernehmen» aus den letzten 100 Einsätzen; Löschen geladener Konzepte nur mit `purge` |
| KZ-11 | Vorbereitung | 8 | offen | Funktion «Einsatzkonzepte» je Einsatztyp ein-/ausschaltbar; Web, PWA und native App; im Demo-Modus ein … | Funktion `cc` je Typ, Web und PWA umgesetzt; native App und Demo-Modus offen |
| WZT-01 | Sicherheit | 6 | umgesetzt | Wer im Wasser arbeitet, startet im Einsatz die Wasserzeit («Ich gehe ins Wasser») und beendet sie («Zurück … |  |
| WZT-02 | Sicherheit | 6 | umgesetzt | Beim Start wählt die Person ihren Kälteschutz (ohne, Neoprenanzug, Trockenanzug); vorgewählt ist die … |  |
| WZT-03 | Sicherheit | 6 | umgesetzt | Der Richtwert in Minuten hängt vom Kälteschutz und von der Wassertemperatur ab; die Tabelle … |  |
| WZT-04 | Sicherheit | 6 | umgesetzt | Die Wassertemperatur kommt von der nächsten BAFU-Station mit Wassertemperatur; die Einsatzleitung kann sie … |  |
| WZT-05 | Sicherheit | 6 | offen | Die laufende Zeit steht bei der Person im Fenster «Einsatzkräfte», in der Personeninfo, als Chip unter dem … | teilweise: Fenster «Wasserzeit und Totmann»; Chip an der Person mit der Personeninfo |
| WZT-06 | Sicherheit | 6 | umgesetzt | Bei der Vorwarnung und beim Erreichen des Richtwerts erhalten die Person und die Einsatzleitung eine … |  |
| WZT-07 | Sicherheit | 6 | umgesetzt | Optional erkennt die App den Aufenthalt im Wasser selbst über den Standort nahe der Gewässerachse (ohne … |  |
| WZT-08 | Sicherheit | 6 | offen | Die Wasserzeit je Person erscheint in der Statistik pro Person (auch «Meine Statistik») und im After … | Statistik mit Etappe 9. Teilweise in 9i: AAR-Abschnitt «Wasserzeiten» (ADR 0036) und Einsatzarchiv (9h); Statistik pro Person fehlt noch. |
| WZT-09 | Sicherheit | 6 | umgesetzt | Austritt, Entfernen aus dem Einsatz und Einsatzende beenden eine laufende Wasserzeit. Im Demo-Modus ist … |  |
| WZT-10 | Sicherheit | 6 | umgesetzt | Die Einsatzleitung setzt den Kälteschutz der übrigen Einsatzkräfte, auch bevor sie ins Wasser gehen; das … |  |
| WZT-11 | Sicherheit | 6 | umgesetzt | Die Wassertemperatur sucht die nächste Station um die PLS und um die Standorte der Einsatzkräfte; solange … |  |
| CL-01 | Vorbereitung | 8 | umgesetzt | Die Verwaltung legt Vorlagen für Checklisten an (Verwaltung → Einsatz → «Checklisten», Recht «Checklisten … | Verwaltung «Checklisten» (Recht `checks`): Punkte als Haken, Zahl oder Text (höchstens 100), Reihenfolge, Deaktivieren; benutzte Vorlagen werden beim Löschen nur deaktiviert |
| CL-02 | Vorbereitung | 8 | offen | Eine Vorlage gilt für alle Einsatzkräfte oder bestimmte Spezialrollen (je Person) oder für Fahrzeugarten … | teilweise: alle Teilnehmenden oder Spezialrollen (nach Kategorie der gewählten Einsatztypen), Einsatztypen; Fahrzeugarten folgen mit den Fahrzeugen |
| CL-03 | Vorbereitung | 8 | offen | Zeitpunkte: beim Annehmen, vor der Abfahrt, nach Einsatzende oder periodisch alle n Tage je Fahrzeug ohne … | teilweise: beim Annehmen, vor der Abfahrt, nach Einsatzende; periodisch je Fahrzeug folgt mit den Fahrzeugen |
| CL-04 | Vorbereitung | 8 | offen | Im Einsatz zeigt das Register «Einsatz» eine Karte mit den Listen der eigenen Person und des eigenen … | teilweise: Seitenfenster «Checklisten» in der Lagekarte, Werte speichern sofort, Abschliessen und Wieder öffnen; Fahrzeuglisten folgen |
| CL-05 | Vorbereitung | 8 | umgesetzt | Zu jedem Punkt lässt sich ein Mangel mit Bemerkung melden und, solange die Liste offen ist, von der … | Mangel mit Bemerkung und «einsatzrelevant», Zurückziehen nur eigene und solange offen, Einsatzlog |
| CL-06 | Vorbereitung | 8 | offen | Listen «nach Einsatzende» erscheinen nach dem Einsatz als Hinweis im Menü und unter «Meine Einsätze», bis … | teilweise: «Meine Checklisten» in der Übersicht bis erledigt, höchstens 30 Tage; Hinweis im Menü folgt mit «Meine Einsätze» |
| CL-07 | Vorbereitung | 8 | offen | Periodische Kontrollen sind ab dem letzten Erledigen alle n Tage fällig, erscheinen den zuständigen … | folgt mit den Fahrzeugen (Etappe 6 offen) |
| CL-08 | Vorbereitung | 8 | offen | Die Verwaltung führt eine Mängelliste je Fahrzeug (Verwaltung → Einsatz → «Mängel»): Mängel erfassen, … | folgt mit den Fahrzeugen |
| CL-09 | Vorbereitung | 8 | offen | Ein Fahrzeug lässt sich als «nicht einsatzbereit» (mit Grund) kennzeichnen. Im Einsatz erscheinen «nicht … | folgt mit den Fahrzeugen |
| CL-10 | Vorbereitung | 8 | umgesetzt | Einsatzlog und After Action Review (Abschnitt «Checklisten und Mängel») enthalten die ausgefüllten Listen … | Einsatzlog (Mängel, Abschliessen, Wieder öffnen), AAR-Abschnitt «Checklisten und Mängel» (9i, ADR 0036), Einsatzarchiv (9h), Datenschutzauszug und Anonymisierung (9c/9e) |
| CL-11 | Vorbereitung | 8 | offen | Funktion «Checklisten» je Einsatztyp ein-/ausschaltbar; Web, PWA und native App (Listen ohne Einsatz über … | teilweise: Funktion `check` je Einsatztyp, Web und PWA; native App und Demo folgen |
| UW-01 | Umwelt | 6 | umgesetzt | Die App zeigt die amtlichen Unwetterwarnungen von MeteoSchweiz (Quelle MeteoAlarm, Quellenangabe … | Web: Ebene «Unwetterwarnungen» auf der Lagekarte, Warngebiete nach Stufe gefärbt, künftige gestrichelt, ⚠ öffnet Ereignis, Gültigkeit, Texte (Sprache der Oberfläche, sonst Deutsch) und Quellenangabe; Quelle MeteoAlarm-Feed Schweiz, Datenquelle «unwetter» unter Rechtliches (11g) |
| UW-02 | Umwelt | 6 | umgesetzt | Gefahrenstufen 2 bis 5 (mässige bis sehr grosse Gefahr); Stufe 1 entfällt. Die Verwaltung wählt die … | Stufen 2–5, Stufe 4 «Extreme» → 5; Gefahrentypen und Mindeststufe in der Verwaltung, Standard: Gewitter, Starkregen, Hochwasser, Regen und Hochwasser, Wind ab Stufe 2 (11g) |
| UW-03 | Umwelt | 6 | umgesetzt | Die Warnungen werden vom Server höchstens alle 10 Minuten abgerufen und zwischengespeichert; fällt die … | Server-Cache 10 Minuten, nach Fehler 1 Minute Pause; letzter Stand bleibt mit Hinweis «nicht erreichbar»; Stand, Dauer und Fehlerart in der Verwaltung (11g) |
| UW-04 | Umwelt | 6 | umgesetzt | Im Einsatz erscheinen die betroffenen Warnungen (Gebiet berührt den PLS, das Suchgebiet oder eine aktuelle … | Betroffen: Gebiet berührt den PLS oder eine höchstens 2 h alte Position von Einsatzkräften, Umkreis 0–30 km (deckt das Suchgebiet ab); Hinweisleiste in der Lagekarte, Fenster «Unwetterwarnungen» und Karte im Register «Einsatz»; alle Warnungen über die Ebene einblendbar (11g) |
| UW-05 | Umwelt | 6 | umgesetzt | Eine neue oder höhere Warnung für den Einsatz erscheint im Einsatzlog (ohne Person) und als Hinweis; die … | Einsatzlog ohne Person (`unwetter`, `unwetter_erhoeht`), je Warnung und Gebiet gemerkt (Tabelle `Unwettermeldungen`), Meldung mit Push an aktive Teilnehmende, wenn «Melden» eingeschaltet (11g) |
| UW-06 | Umwelt | 6 | umgesetzt | Ohne Einsatz zeigt die Karte die Warnungen, wenn die Verwaltung «Auch ohne Einsatz» eingeschaltet hat | Web: Die neue Oberfläche hat keine Karte ohne Einsatz; die Warnungen erscheinen ohne Einsatz als Liste auf der Seite «Einsätze», wenn «Auch ohne Einsatz» eingeschaltet ist (sonst 403 `unwetter.ohne_einsatz`) (11g) |
| UW-07 | Umwelt | 6 | umgesetzt | Verwaltung → Karte & Daten → «Unwetterwarnungen»: Gefahrentypen, Mindeststufe, Anzeige ohne Einsatz, … | Verwaltung → Lage → «Unwetterwarnungen» (Recht «Karte und Daten»): Typen, Mindeststufe, ohne Einsatz, Melden, Umkreis, Quelle mit Lizenz und Link auf die Bedingungen, «Jetzt abrufen» mit Stand (11g) |
| UW-08 | Umwelt | 6 | offen | Funktion «Unwetterwarnungen» je Einsatztyp ein-/ausschaltbar; Web, PWA und native App mit demselben … | teilweise: Funktion `meteo` je Einsatztyp, Web und PWA, im Demo-Modus aus; native App folgt mit den NT-Punkten |
| UW-09 | Umwelt | 6 | umgesetzt | Im Fenster «Ansicht» lassen sich unter «Unwetterwarnungen» die Gefahrentypen einzeln ein- und ausblenden … | Web: Unterliste der in der Verwaltung eingeschalteten Typen mit Zahl aktueller Warnungen, Wahl pro Gerät (`sw_unwetter_aus`), wirkt nur auf die Kartenebene (11g) |
| UW-10 | Umwelt | 6 | umgesetzt | Im Fenster «Ansicht» sind die Gruppen mit Unterlisten zuklappbar («Feste Standorte», «Geodaten», … | Web: Gruppen mit Unterliste («Partnerorganisationen», «Unwetterwarnungen») mit Pfeil zuklappbar, standardmässig zu, pro Gerät gemerkt (`sw_ansicht_offen`); weitere Unterlisten (feste Standorte, Geodaten, Abschnitte) hat die neue Ansicht nicht (11g) |
| TM-01 | Sicherheit | 6 | umgesetzt | Die App überwacht Einsatzkräfte bei fehlender Bewegung oder Meldung: überwacht wird, wer eine in der … |  |
| TM-02 | Sicherheit | 6 | umgesetzt | Bewegt sich eine überwachte Person über die eingestellte Zeit (Standard 5 min) weniger als die … |  |
| TM-03 | Sicherheit | 6 | umgesetzt | Antwortet die Person nicht mit «OK» innert der eingestellten Zeit (Standard 60 s), meldet die App dies der … |  |
| TM-04 | Sicherheit | 6 | umgesetzt | Bleibt auch danach (Standard 60 s) jede Reaktion aus, löst die App automatisch einen Notruf aus wie bei … |  |
| TM-05 | Sicherheit | 6 | umgesetzt | Meldet ein Gerät über die eingestellte Zeit (Standard 5 min) keinen Standort mehr, erhält nur die … |  |
| TM-06 | Sicherheit | 6 | umgesetzt | Eine Meldung endet mit «OK» der Person, mit erkannter Bewegung, mit «Kontakt hergestellt» der … |  |
| TM-07 | Sicherheit | 6 | umgesetzt | Verwaltung → Funktionen → «Totmann»: überwachte Rollen und Einrückoptionen, Wasserzeit, Stillstand und … |  |
| TM-08 | Sicherheit | 6 | umgesetzt | Funktion «Totmann» je Einsatztyp ein-/ausschaltbar, standardmässig aus (AG); Web, PWA und native App mit … |  |
| TM-09 | Sicherheit | 6 | offen | Gespeicherte Totmann-Meldungen (mit letztem Standort und Zeitpunkt) erscheinen im Datenschutzauszug, … | Datenschutzauszug mit Etappe 9 |
| FO-01 | Dokumente | 8 | umgesetzt | Einsatzkräfte nehmen im Einsatz mit der Kamera des Geräts ein Foto auf (Fenster «Fotos», Knopf «Foto … | Aufnahme mit Bemerkung, Standort und Genauigkeit (abwählbar); Blickrichtung aus dem GPS, Kompass mit der nativen App |
| FO-02 | Dokumente | 8 | umgesetzt | Das Gerät verkleinert das Foto vor dem Senden (Standard: längste Seite 1600 Pixel, JPEG-Qualität 75 %) und … | Verkleinern auf dem Gerät mit Vorschau; der Server entfernt EXIF ohne Bildbibliothek (ADR 0023) |
| FO-03 | Dokumente | 8 | offen | Ohne Verbindung wartet das Foto auf dem Gerät und wird nachgesendet, sobald die Verbindung zurück ist; als … | Server prüft 24 Stunden und Einsatzende; Warteschlange ohne Verbindung folgt |
| FO-04 | Dokumente | 8 | offen | Die Fotos erscheinen als Kartenebene «Fotos» (Vorschaubild mit Blickkegel, Popup, im Fenster «Ansicht» … | Kartenebene «Fotos» und Liste im Seitenfenster; Blickkegel und Zähler neuer Fotos folgen |
| FO-05 | Dokumente | 8 | offen | Die Grossansicht erlaubt Blättern, «Auf der Karte», Navigieren zum Aufnahmeort, Speichern, Bemerkung … | Öffnen, Auf der Karte, Bemerkung ändern, Löschen mit Einsatzlog; Blättern und Navigieren folgen |
| FO-06 | Dokumente | 8 | offen | Sichtbar sind die Fotos für aktive Teilnehmende und die Einsatzleitung; nie in der öffentlichen Ansicht … | Im Einsatz für aktive Teilnehmende und Einsatzleitung; nach dem Einsatz und im AAR mit Etappe 9 |
| FO-07 | Dokumente | 8 | umgesetzt | Die Bilder liegen nur auf dem Server, nicht im Webroot, und sind nur über die API mit Anmeldung abrufbar | Bilder in der Datenbank, Abruf nur über die API mit Anmeldung |
| FO-08 | Dokumente | 8 | umgesetzt | Verwaltung → Funktionen → «Fotos» (Recht «Funktionen»): Speicher je Einsatz (Standard 200 MB), Bildgrösse … | Seite «Fotos» in der Verwaltung (Recht `cfg_func`) |
| FO-09 | Dokumente | 8 | offen | Das Lagebild (PDF) kann ausgewählte Fotos mit Zeit, Person (nicht bei anonymer Ausgabe), Standort, … | Lagebild und AAR mit Etappe 9 |
| FO-10 | Dokumente | 8 | offen | Datenschutz: Fotos mit Standort sind Personendaten und können Dritte zeigen. Sie werden mit dem Einsatz … | Löschen und Anonymisierung mit Etappe 9 |
| FO-11 | Dokumente | 8 | offen | Funktion «Fotos mit Standort» je Einsatztyp ein-/ausschaltbar; Web, PWA und native App; im Demo-Modus … | Funktion `photos` je Einsatztyp schaltbar; native App und Demo folgen |
| ER-01 | Kommunikation | 7 | offen | Jede native App (Android, iOS; Browser werden nicht verfolgt) meldet beim Start und bei Änderungen seinen … | Server bereit (`/geraete/zustand`); Meldung aus der nativen App folgt |
| ER-02 | Kommunikation | 7 | umgesetzt | Der Server bewertet jedes Gerät mit einer Ampel (erreichbar, eingeschränkt, nicht erreichbar) samt … | Ampel mit Gründen im Server |
| ER-03 | Kommunikation | 7 | umgesetzt | Stiller Test: In einstellbarem Abstand (Standard alle 7 Tage, ein-/ausschaltbar) sendet der Server ohne … | stiller Push, Quittung `/geraete/quittung` |
| ER-04 | Kommunikation | 7 | umgesetzt | Verwaltung → Personen → «Erreichbarkeit» (eigenes Recht «Erreichbarkeit der Geräte prüfen»): Zählung nach … | Verwaltung «Erreichbarkeit», Recht `reach` |
| ER-05 | Kommunikation | 7 | umgesetzt | Optionaler regelmässiger Probealarm: sichtbarer Testalarm (wie der persönliche Testalarm, EI-42) mit … | Rhythmus, Wochentag, Uhrzeit, Gruppen; entfällt bei laufendem Einsatz |
| ER-06 | Kommunikation | 7 | umgesetzt | Ohne Cron: Fälligkeiten prüft der Server bei angemeldeten Aufrufen; mehrere gleichzeitige Anfragen lösen … | `POST /faelligkeiten` und Cron (ADR 0022) |
| ER-07 | Kommunikation | 7 | umgesetzt | «Meine Einsätze» zeigt der Person einen Hinweis mit Gründen, wenn eigene Apps nicht oder nur eingeschränkt … | Hinweis in der Übersicht der Organisation |
| ER-08 | Kommunikation | 7 | offen | Datenschutz: Der Gerätezustand ist Personendaten; er ist in Datenauskunft und Löschung enthalten, entfällt … | Datenauskunft und Löschung mit Etappe 9 |
| ER-09 | Kommunikation | 7 | umgesetzt | Grenze: Der Probealarm wird nicht je Person quittiert; Browser werden nicht verfolgt | Grenze übernommen |
| ER-10 | Kommunikation | 7 | offen | Stiller Test der Partnerorganisationen (#60): Einmal am Tag (ein-/ausschaltbar, Standard ein) prüft der … | mit den Partnerorganisationen (Etappe 10) |
| FS-01 | Plattform | 2 | umgesetzt | Alle Seiten der Web-Oberfläche (Einsatz-App, Verwaltung, öffentliche Ansicht, Funk-Gastseite, … | Alle bisherigen Seiten; neue Seiten verwenden die gemeinsamen Farbvariablen |
| FS-02 | Plattform | 2 | umgesetzt | Jede Person wählt das Farbschema je Gerät und Browser: «Automatisch (wie Gerät)» (Standard), «Dunkel» oder … | Wahl im Profil, Knopf ☀️/🌙 in der Kopfzeile |
| FS-03 | Plattform | 2 | umgesetzt | Bei «Automatisch» folgt die Oberfläche der Geräteeinstellung auch während der Anzeige; die Farbe der … | |
| FS-04 | Plattform | 1 | umgesetzt | Kartensymbole, Kartenbeschriftungen und das Profil der Fliessgeschwindigkeit bleiben in beiden Schemata … | Karten-Kacheln im Nachtmodus gedimmt, Symbole und Beschriftungen unverändert |
| FS-05 | Plattform | 1 | offen | Grenze: Die native App (Flutter) hat keine eigene Wahl hell/dunkel (folgt dem Gerät; Nachtmodus siehe … |  |
| FS-06 | Plattform | 1 | umgesetzt | Nachtmodus (rot): Zusätzlich zu hell und dunkel gibt es ein rotes Schema, in dem die ganze Oberfläche samt … | Farbschema «Nacht (rot)» und «Nacht automatisch» (Sonnenstand am Einsatzort) im Profil; Web |
| FS-07 | Plattform | 1 | umgesetzt | Handschuhmodus: Je Gerät lassen sich Knöpfe, Listenzeilen, Auswahlfelder, Kontrollkästchen, Kartenknöpfe … | Handschuhmodus im Profil und im Fenster «Ansicht» der Lagekarte; Web |
| FS-08 | Plattform | 1 | umgesetzt | Bildschirm wach halten: Je Gerät lässt sich einschalten, dass der Bildschirm nicht abdunkelt, solange ein … | Bildschirm wach halten (Wake Lock) auf der Lagekarte; Web |
| FS-09 | Plattform | 1 | offen | Nachtmodus, Handschuhmodus und Wachhalten gibt es auch in der nativen App (Einstellungen, Abschnitt … |  |
| FS-10 | Plattform | 1 | offen | Grenze: Grosse Kacheln für SOS, Wasserzeit und Nachricht im Handschuhmodus sind nicht umgesetzt |  |
| ST-01 | Einsatz | 4 | umgesetzt | Funktion «Statusmeldungen und Eintreffzeit der Einsatzkräfte», je Einsatztyp ein-/ausschaltbar. Jede … | Funktion `status` je Einsatztyp; Web und Demo |
| ST-02 | Einsatz | 4 | umgesetzt | Globale Statusliste in der Verwaltung (Einsatz → «Status»): Name, Farbe, Reihenfolge, «zählt als … | Verwaltung «Status» (`/status-einstellungen`): Liste, Systemstatus nicht löschbar, eigene Status, zählt als verfügbar |
| ST-03 | Einsatz | 4 | umgesetzt | Jede Einrückoption erhält ein Ziel (PLS, Posten gemäss geladenem Einsatzkonzept, fester Standort, kein … | Ziel, Folgeziel und Anfangsstatus je Einrückoption; Posten aus dem geladenen Einsatzkonzept über `ILagestand` |
| ST-04 | Einsatz | 4 | umgesetzt | Automatik anhand des Standorts, serverseitig (Web, native App und Hintergrundstandort wirken gleich): … | Automatik im Server bei jeder Standortmeldung (`Statusdienst.AutomatikAsync`), Radien je Einsatztyp |
| ST-05 | Einsatz | 4 | umgesetzt | Eintreffzeit: Luftlinie zum Ziel mal Umwegfaktor (Vorgabe 1.4) geteilt durch die geglättete … | Luftlinie × Umwegfaktor ÷ geglättete Geschwindigkeit, Rückfallgeschwindigkeit, OSRM/Valhalla höchstens jede Minute oder nach 500 m, Verbindungstest |
| ST-06 | Einsatz | 4 | umgesetzt | Status setzen: die Person selbst, die Einsatzleitung für andere und die Automatik; das Log nennt, wer bzw. … | `PUT /einsaetze/{id}/status`, Log «status»/«eta» mit Person bzw. Automatik, manuelle Eintreffzeit |
| ST-07 | Einsatz | 4 | umgesetzt | «Im Wasser» ist in beide Richtungen mit der Wasserzeit gekoppelt; nach dem Ende gilt wieder der Status … | «Im Wasser» startet und beendet die Wasserzeit und umgekehrt (`IStatusEmpfaenger`, `ITeilnahmestatus`) |
| ST-08 | Einsatz | 4 | umgesetzt | Ziel: Die Einsatzleitung kann einer Person jederzeit ein neues Ziel geben (PLS, Posten, Markierung, fester … | `PUT /einsaetze/{id}/ziel`, Push «Neues Ziel» an die Person, Person selbst nur Punkt oder kein Ziel |
| ST-09 | Einsatz | 4 | umgesetzt | Warnung «Unterwegs / Ziel unbekannt», je Einsatztyp einschaltbar: Entfernt sich jemand vor Ort mehr als … | Status «Ziel unbekannt» ausserhalb des doppelten Radius, nur für die Einsatzleitung sichtbar |
| ST-10 | Einsatz | 4 | umgesetzt | Anzeige: Karte «Mein Status» mit Statusknöpfen, Eintreffzeit, «Zum Ziel» und «Ziel entfernen»; Fenster … | Karte «Mein Status», Status und Eintreffzeit je Person, Gruppierung nach Rolle oder Status mit Zähler; «Zum Ziel» folgt mit der Navigation der nativen App |
| ST-11 | Einsatz | 4 | offen | Auswertung: Replay zeigt den Status je Person, das AAR den Abschnitt «Statusverlauf», die Statistik pro … | Statuswechsel stehen im Einsatzlog; Replay, AAR-Abschnitt und Statistik offen |
| ST-12 | Einsatz | 4 | umgesetzt | Datenschutz: Status, Ziel und Verlauf sind Personendaten und in Datenauskunft, Löschung und Anonymisierung … | Spalten der Teilnahme im allgemeinen Datenexport und in der Datenauskunft; Austritt löscht Status und Ziel, die Anonymisierung löst die Teilnahme vom Konto und löscht das Ziel |
| ST-13 | Einsatz | 4 | umgesetzt | Grenze: Keine Benachrichtigung beim Eintreffen; externe Einsatzkräfte ohne Status | Keine Benachrichtigung beim Eintreffen, Externe ohne Status |
