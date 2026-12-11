# Etappen

Reihenfolge aus dem Konzept zu Issue #315 (`FACHGEBIETE.md`, Abschnitt «Reihenfolge», im Repository `freakinChuck/SwiftwaterRescueApp`). Jede Etappe endet mit lauffähigen, getesteten Teilen von der Datenbank bis zur Oberfläche, ab Etappe 3 auch mit einem Lauf des Migrationswerkzeugs gegen echte Daten. Fortschritt je Anforderung in [PARITAET.md](../PARITAET.md).

| Etappe | Inhalt | Ergebnis | Stand |
|---|---|---|---|
| 0 | **Grundgerüst**: Repository, Lösungsstruktur, CI/CD, Azure-Umgebung (Bicep) und IIS-Paket, SharedKernel, Architekturtests, Angular-Hülle mit Übersetzung | leere Anwendung läuft auf Azure und IIS | abgeschlossen |
| 1 | **Plattform und Identität**: Mandanten-Katalog, Anmeldung, Sitzungen, Rechte als Policies, Mandantenwahl ([Details](etappe-1.md)) | Anmeldung und Wechsel zwischen Organisationen | abgeschlossen |
| 2 | **Organisation**: Mitgliedschaften, Benutzerrollen, Einsatzgruppen, Abwesenheiten, Ausbildung, Kalender ([Details](etappe-2.md)) | Verwaltung der Personen | umgesetzt, Abnahme offen |
| 3 | **Einsatzkonfiguration** und Beginn **Migrationswerkzeug** ([Details](etappe-3.md)) | Einsatztypen einstellbar, erste Migration einer echten Organisation | umgesetzt, Abnahme offen |
| 4 | **Einsatz-Kern**: Alarm, Teilnahme, Einsatzleitung, Nachrichten, Log, Echtzeit über SignalR, Push ([Details](etappe-4.md)) | Einsatz von Alarm bis Ende im Web | umgesetzt, Abnahme offen |
| 5 | **Lage und Geodaten**: Karte, Markierungen, PLS, Suchgebiet, Flussdistanz, abgesuchte Strecken; Start **Flutter-Umstellung** ([Details](etappe-5.md)) | Einsatz mit Karte im Web und in der App | umgesetzt, Abnahme offen |
| 6 | **Sicherheit**, **Mittel**, **Umwelt**: SOS, Totmann, Wasserzeit, Helikopter, Pegel ([Details](etappe-6.md)) | Einsatzkräfte geschützt, Messwerte und Helikopter auf der Karte | umgesetzt, Abnahme offen |
| 7 | **Kommunikation** komplett: E-Mail-Alarm, Funk und Konferenz, Gäste, Erreichbarkeit ([Details](etappe-7.md)) | Alarmierung per E-Mail, Funk | umgesetzt, Abnahme offen |
| 8 | **Vorbereitung** und **Dokumente** ([Details](etappe-8.md)) | Konzepte, Checklisten, Übungen, Ablage, Fotos | 8a umgesetzt (Dokumente, Fotos), 8b Checklisten, Übungen, Übungselemente und Einsatzkonzepte umgesetzt |
| 9 | **Auswertung** und **Datenschutz** ([Details](etappe-9.md)) | Statistik, Replay, AAR, Archiv, Anonymisierung, Auszüge | 9a Aufzeichnung und Replay, 9b Rechtliches, 9c Auszug und Export, 9d Statistik, 9e Anonymisierung, 9f After Action Review, 9g Einsatzfeedback und AAR-Arbeitsplatz, 9h Einsatzarchiv, 9i Lagebild und Einsatzlog umgesetzt |
| 10 | **Foederation**, **Assistent**, **Oeffentlich** (inkl. Demo-Mandant) ([Details](etappe-10.md)) | Partner, KI, öffentliche Ansicht | 10a Öffentliche Ansicht, 10b Demo-Modus, 10c AI-Assistent, 10d-1 Partner-Verbindung, 10d-2 gemeinsame Einsätze, 10d-3 gemeinsame Lage und Rettlinge, 10d-4 gemeinsame Konferenz und Übungen umgesetzt |
| 11 | **Parität und Umschaltung**: Paritätsliste schliessen, Lasttest, Migration aller Organisationen, App-Version mit neuer Server-Adresse ([Details](etappe-11.md)) | Umschaltung | 11a Versionen und Anzeigemodi, 11b Bedienungsanleitung umgesetzt |

Hinweis zu Etappe 5: iOS-Builds der Flutter-App brauchen macOS-Runner; das Repository ist öffentlich, damit stehen sie ohne Bezahlplan zur Verfügung (siehe [BETRIEB.md](../BETRIEB.md#github-ohne-bezahlplan)).
