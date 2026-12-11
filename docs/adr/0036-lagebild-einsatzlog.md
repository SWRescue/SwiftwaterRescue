# ADR 0036: Lagebild, Einsatzlog mit Nachrichten und weitere AAR-Abschnitte

Status: vorgeschlagen (11.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Die Einsatzleitung übergibt Partnern (Polizei, Feuerwehr, Einsatzzentrale) einen festen Stand der Lage (LO-21, PHP `sitrep.js` mit jsPDF im Browser). Im Einsatzlog fehlten die Nachrichten im Volltext (LO-01). Im After Action Review fehlten die Abschnitte «Wasserzeiten» und «Checklisten und Mängel» (LO-13, WZT-08, CL-10). Ihre Daten liegen in den Modulen Sicherheit und Checklisten.

## Entscheid
- **Lagebild auf dem Server**: `POST /einsaetze/{id}/lagebild/pdf` mit `anonym`, `sprache`, optionalem Ausschnitt `[S, W, N, O]` und dem Suchgebiet als Linienzüge. Erlaubt ist das nur der Einsatzleitung bei eingeschalteter Funktion `sitrep`.
  - Das Suchgebiet rechnet der Browser (Gewässernetz). Der Server prüft nur Form und Grösse (höchstens 50 000 Punkte, Fehler `lagebild.ungueltig`).
  - Den Stand der Lage (PLS, PLS der Rettlinge, Fliessgeschwindigkeit, Markierungen) liefert der neue Contract `ILagestand` (Lage.Contracts).
- **Skizze statt Kartenbild**: Der Server lädt keine Kacheln. Das PDF zeigt eine Vektorskizze:
  - Inhalt: Suchgebiet, Markierungen, Externe, Standorte der Einsatzkräfte, Rettlinge und PLS.
  - Dazu Nordpfeil, Massstab und Legende.
  - Der neue Dokumentblock `Skizze` (SharedKernel) wird im PDF gezeichnet; Word zeigt nur einen Hinweis.
  - PLS in LV95 (Näherungsformel swisstopo) und WGS84.
- **Inhalt**:
  - Lage: PLS, Zeitpunkt, Fliessgeschwindigkeit und Drift.
  - Rettlinge mit Stand.
  - Einsatzkräfte je Spezialrolle, mit Namen ausser bei «anonym».
  - Externe, Aufträge (Markierungen mit Auftrag) und Markierungen.
  - Die letzten 20 Log-Einträge.
  - Logo und Organisation aus der Einrichtung des After Action Review.
  - Im Einsatzlog steht «Lagebild erstellt» bzw. «… (anonym)».
- **Nachrichten im Log**: `EinsatzDienst.LogMitNachrichtenAsync` mischt die Nachrichten als Art `nachricht` ein, mit Text und Empfängern. Die Kennungen sind negativ, damit sie nicht mit Logeinträgen kollidieren. Das gilt für die Einsatz-App, «Meine Einsätze» und das Review-Dokument. Das Einsatzarchiv übernimmt sie nicht, weil die Nachrichten dort eigene Dateien sind.
- **Gross-Modus**: Die Logkarte der Einsatz-App öffnet das Log bildschirmfüllend, neueste Einträge zuerst.
- **AAR-Abschnitte aus anderen Modulen**: Der Contract `IReviewquelle` (Einsaetze.Contracts) liefert Tabellen mit Zellen.
  - Eine Zelle ist ein Text, ein Übersetzungsschlüssel, eine Person, ein Zeitpunkt oder eine Dauer.
  - Personen ersetzt das Einsatzmodul durch Namen oder Pseudonyme; Freitexte bereinigt es bei «anonym».
  - Sicherheit liefert «wt» (Wasserzeiten), Checklisten liefert «chk» (Listen und gemeldete Mängel).
  - Beide Abschnitte sind neu im Standard der Einrichtung.

## Folgen
- Das Lagebild sieht anders aus als im PHP (keine Luftbildkarte). Dafür ist es unabhängig von Kartendiensten und auch auf dem Server erzeugbar.
- Weitere Module können über `IReviewquelle` Abschnitte beitragen, ohne dass das Einsatzmodul sie kennt.
- Offen:
  - Statusverlauf «st» (folgt mit den Status der Einsatzkräfte, ST-*).
  - Fahrten und «Suchgebiet erreicht» im Log (EK-05/06).
  - Lagebild in der nativen App.
  - Link zur öffentlichen Ansicht (Etappe 10).
