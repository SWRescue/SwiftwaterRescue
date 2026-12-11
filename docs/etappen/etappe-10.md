# Etappe 10: Föderation, Assistent, Öffentlich

Ziel laut Konzept: **Partner, KI, öffentliche Ansicht** (inklusive Demo-Modus). Die Etappe kommt in aufbauenden PRs: 10a öffentliche Ansicht, 10b Demo-Modus, 10c AI-Assistent, 10d Partnerorganisationen (10d-1 Verbindung, 10d-2 gemeinsame Einsätze, 10d-3 gemeinsame Lage und Rettlinge, 10d-4 gemeinsame Übungen und Konferenz). Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0037](../adr/0037-oeffentliche-ansicht.md), [ADR 0038](../adr/0038-demo-modus.md) [ADR 0039](../adr/0039-ai-assistent.md) und [ADR 0040](../adr/0040-foederation.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Öffentliche Ansicht | Einsatzleitung schaltet im Menü der Lagekarte (Funktion `pub`) einen Link ohne Anmeldung ein und aus, standardmässig anonym, wahlweise mit Einsatzlog; Link und QR-Code; bei vorbereiteten Übungen in der Verwaltung «Planungen» schon vor dem Start mit Warteseite; Seite `/oeffentlich/{mandant}/{token}` mit Suchgebiet, PLS, Fliessgeschwindigkeit, Kräften, Externen, Rettlingen, Markierungen, Fenster «Ansicht», Zentrieren und automatischer Übersicht; nach dem Ende nur «beendet» | OE-01 bis OE-05 | 10a umgesetzt |
| 2 | Demo-Modus | Einsatz-App unter `/demo` mit Demo-Server im Browser (Interceptor für die Organisation `_demo`), Stand im sessionStorage, Beispiel an der Reuss oder leer, Simulation (Annahme, Fahrt, Rollen, Markierungen, Nachrichten, Fund und Rettung, Helikopter), Schalter für Simulation und Leitungsrechte, Alarm «DEMO –» | DM-01 bis DM-08 | 10b umgesetzt (ohne DM-08, native App, Messstationen und Fahrzeuge) |
| 3 | AI-Assistent | Modul `Assistent`: Anbieter OpenAI-kompatibel oder Anthropic über HTTP, Schlüssel verschlüsselt, Freigabe je Rolle, Funktion und Einsatztyp (Aus, Auf Abruf, Begleitend), eigene Wahl, Datenschutzfilter je Einsatztyp, Tageslimiten und Verbrauch; Fenster in AAR, Einsatzlog, Lagekarte, Statistik und «Meine Einsätze» mit freien Fragen | AI-01 bis AI-09 | 10c umgesetzt (ohne konkrete Übungselemente AI-09 und native App) |
| 4 | Partnerorganisationen | Modul `Foederation`: Vereinbarungen (extern mit Adresse und Schlüssel, intern über Mandanten), Freigaben, signiertes Protokoll v1 mit Einmalwert und Zeitfenster, Verbindungstest in beide Richtungen; danach verknüpfte Einsätze, gemeinsame Rettlinge und Kanal | PO-01 bis PO-13 | 10d-1 umgesetzt (PO-01, 02, 13); 10d-2 umgesetzt (PO-03, 04, 05, 12; PO-09 teilweise); 10d-3 umgesetzt (PO-08; PO-06, PO-07 teilweise); 10d-4 umgesetzt (PO-09, PO-10) |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
- **Neuer Token beim Wiedereinschalten**: Ausschalten löscht den Link, damit ein verteilter Link sicher ungültig wird.
- **Gewässernetz nur um die PLS** des Einsatzes und nur vom Server; ohne Netz zeigt die Seite den Kreis (ADR 0037).
- **Planungen**: Den Link einer vorbereiteten Übung schaltet die Verwaltung der Planungen; nach dem Start übernimmt die Einsatzleitung.
- **Native App**: Die öffentliche Ansicht ist eine Web-Seite; die Leitung teilt den Link aus der Web-App.
- **Demo-Modus**: Läuft nur im Web; die native App folgt mit Etappe 11. Beim Start «ohne Daten» übernimmt das Demo noch keine Vorgaben der Organisation (DM-08).
- **AI-Assistent**: Daten liefert das zuständige Modul über `IAssistentquelle` mit den Rechten der Ansicht. Freie Fragen werden nie gespeichert; der Verlauf (höchstens zehn Wortwechsel) lebt nur im Fenster. Konkrete Übungselemente (AI-09) und der Assistent in der nativen App folgen.
