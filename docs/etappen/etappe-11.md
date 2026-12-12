# Etappe 11: Parität und Umschaltung

Ziel laut Konzept: **Paritätsliste schliessen, Lasttest, Migration aller Organisationen, App-Version mit neuer Server-Adresse**. Die Etappe kommt in aufbauenden PRs: 11a Plattform (Versionen, Anzeigemodi), danach die übrigen offenen Punkte der Paritätsliste nach Fachgebiet, zuletzt Lasttest und Umschaltung. Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0041](../adr/0041-versionen-und-anzeige.md) und [ADR 0042](../adr/0042-statusmeldungen.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Versionen und Release | Datei `VERSION`, Workflow «Release» mit `aenderungen.json`, Stand zwischen Releases, öffentliche Systeminfo mit Kennung, Hinweis «Neue Version verfügbar», «Was ist neu», Versionswechsel im Applikationslog, Verwaltung «Versionen» | VS-01 bis VS-07, VS-09 bis VS-11 | 11a umgesetzt (ohne native App) |
| 2 | Anzeigemodi | Nachtmodus rot (fest oder nach Sonnenstand), Handschuhmodus, Bildschirm wach halten | FS-04, FS-06 bis FS-08 | 11a umgesetzt (Web) |
| 3 | Bedienungsanleitung | Bereich «Hilfe» mit zehn Kapiteln in Markdown, Anzeige ohne Anmeldung, «?» in der Kopfzeile je Bereich, Bildschirmfotos aus dem Demo-Modus, Rückfall auf Deutsch | BA-01 bis BA-04, ML-06, ML-07 | 11b umgesetzt (Kapitel deutsch) |
| 4 | Statusmeldungen und Eintreffzeit | Statusliste und Einstellungen («Status»), Automatik anhand des Standorts, Eintreffzeit über Luftlinie oder Routingdienst (OSRM, Valhalla), Ziel je Einrückoption und durch die Einsatzleitung, Kopplung mit der Wasserzeit, «Mein Status» und Gruppierung im Einsatz, Demo | ST-01 bis ST-10, ST-12, ST-13 | 11c umgesetzt (Web); ST-11 mit der Auswertung |
| 5 | Einsatz auf der Lagekarte | Eigener Standort (blauer Punkt, Genauigkeit, LV95/GMS), Standort von Hand, Personeninfo mit Zentrieren und Folgen, Fundort über die Karte, Externe eckig, Hinweis «nicht teilgenommen», Wahl des laufenden Einsatzes, PLS anderer Einsätze, Fahrterkennung mit Ortschaften und «Suchgebiet erreicht» im Log | EK-01, EK-03 bis EK-09, EX-03, RE-02, EI-25; teilweise EI-35, EI-37 | 11d umgesetzt (Web und Server) |
| 6 | Auswertung und Verwaltung | Fahrten (Anzahl, km) und «Suchgebiet erreicht» in der Statistik pro Person und unter «Meine Einsätze»; Verwaltung nach Kategorien mit Suche und Auswahlliste am Handy; Hinweise verschwinden von selbst; Zwischenspeicher-Regeln bei IIS; Prüfung der Plattformpunkte | LO-01, LO-05, LO-06, VW-01 bis VW-05, VW-08, RB-04, RB-06, RB-08 bis RB-10, RB-12, RB-13, RB-15, RB-16 | 11e umgesetzt |
| 7 | Lagekarte II | Kartendrehung mit Kompass, Startansicht und Kamerafokus, Richtungskegel am eigenen Standort, Koordinaten im gewählten System und Navigation 🧭, Namen fester Standorte, Warnungen in der Flussdistanz | KA-04 bis KA-06, KA-08, KA-09, KA-17, MB-10, WZ-02 bis WZ-04 | 11f umgesetzt (Web) |
| 8 | Unwetterwarnungen | Warnungen von MeteoSchweiz (MeteoAlarm) als Kartenebene, betroffene Warnungen im Einsatz mit Log und Meldung, Liste ohne Einsatz, Typen pro Gerät, zuklappbare Gruppen in der Ansicht, Verwaltung mit Test | UW-01 bis UW-10 | 11g umgesetzt (Web; native App folgt) |
| 9 | Pegelwarnung und Schwallbetriebe | Überwachung der Stationen zu Beginn und flussaufwärts, Warnung mit Log und Meldung, Einstellungen, Schwallbetriebe als Eigenschaft fester Standorte mit Vorgabe | PA-18 bis PA-20 | 11h umgesetzt (Web; native App folgt) |
| 10 | Nachzügler Datenschutz, Replay, Statistik | Standortraster mit der Aufzeichnung löschen, Abdeckung, Status und Notrufe im Replay, AAR «Statusverlauf», Eintreffzeit Ø, Zeit vor Ort und Wasserzeit in der Statistik, Gerätezustand unter Rechtliches, stiller Test der Partner mit Ampel, Notruf und Vorgaben der Organisation im Demo | SG-25, SG-26, TM-09, ER-08, SO-05, ST-11, WZT-08, ER-10, SO-07; teilweise DM-08 | 11i umgesetzt (Web und Server) |
| 11 | Installierbare Web-App | Manifest und Symbole je System, ein Service Worker für Offline-Start, Zwischenspeicher der API mit Hinweis «Stand vom …», Updates zuerst übers Netz, Push; in der nativen App ohne Web-Push und Installation | RB-01, RB-11, PW-01 bis PW-06 | 11j umgesetzt (Web) |
| 12 | Fahrzeuge | Fahrzeugarten mit Aufnahmen, Fahrzeuge mit iBeacon, Sichtungen mit Verbund (verladen, angehängt) automatisch und von Hand, Personen an Bord, Sichtbarkeit, Mängelliste und «nicht einsatzbereit», Ebene auf der Lagekarte, Log, Replay und Demo; BLE-Scan in der nativen App folgt | FZ-01 bis FZ-05, FZ-07 bis FZ-11, FZ-13, FZ-15, CL-08, CL-09, BE-12 | 11k umgesetzt (Server und Web) |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
- **Anzeigemodi je Gerät**: Nacht, Handschuh und Wachhalten gelten für das Gerät, nicht für das Konto.
- **«Was ist neu» erst ab der zweiten Version**: Beim ersten Besuch merkt sich der Browser die Version ohne Anzeige.
- **Anleitung zuerst deutsch**: Die Übersetzung der Kapitel folgt; bis dahin zeigt die Hilfe das deutsche Kapitel mit Hinweis (ML-07).
- **Stand nur angemeldet**: Auch auf dem Testsystem sehen nur angemeldete Personen Commit und Umgebung.
