# ADR 0037: Öffentliche Ansicht

Status: vorgeschlagen (11.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Die Einsatzleitung will Aussenstehenden (Einsatzzentrale, Behörden, Angehörige von Partnern) die Lage zeigen, ohne ihnen ein Konto zu geben (OE-01 bis OE-05). Im PHP steuert das `incident/public` mit einem Token am Einsatz. Bei vorbereiteten Übungen soll der Link schon vor dem Start verteilt werden können.

## Entscheid
- **Link mit Token**: Die Tabelle `OeffentlicheLinks` (Modul Einsaetze) hält je Einsatz oder je Planung einen Link.
  - Gespeichert werden der SHA-256-Hash des Tokens (Suche) und der Token geschützt über `IGeheimnisschutz` (Anzeige für die Leitung).
  - Ausschalten löscht den Link; ein neues Einschalten erzeugt einen neuen Token. Der alte Link ist damit ungültig (OE-01).
  - Der Link einer Planung wird beim Start an den neuen Einsatz gebunden. Bis dahin zeigt er «wartet» mit dem Titel (OE-05).
  - Löschen einer Planung löscht ihren Link; beim Löschen des Einsatzes fällt er mit (Fremdschlüssel).
- **Rechte**: Ein- und Ausschalten nur durch die Einsatzleitung bei eingeschalteter Funktion `pub` und laufendem Einsatz, bei Planungen mit dem Recht der Planungsverwaltung und nur vor dem Start. Jede Änderung steht im Einsatzlog (`oeffentlich_ein`, `oeffentlich_aus`, `oeffentlich_geaendert`).
- **Routen ohne Anmeldung** (Tag «Oeffentlich»):
  - `GET /oeffentlich/{token}`: Zustand (`wartet`, `laeuft`, `beendet`), Eckdaten, Lage und auf Wunsch das Log.
  - `GET /oeffentlich/{token}/lagebild`: Lagebild ohne Ersteller der Markierungen und ohne abgesuchte Strecken, dazu die wirksamen Flusssperren ohne Namen.
  - `GET /oeffentlich/{token}/gewaessernetz`: Gewässernetz nur um einen PLS des Einsatzes, Radius 5–30 km. Damit lässt sich der Link nicht als allgemeiner Kartendienst missbrauchen.
  - Das Modul Lage prüft den Token über den Contract `IEinsatzZugriff.OeffentlichAsync`; ein ungültiger oder beendeter Link gibt `oeffentlich.ungueltig` (404).
- **Datensparsamkeit**:
  - Konten erscheinen nur mit Ersatzkennungen (Hash aus Link und Konto), nie mit ihrer echten Kennung.
  - Standorte nur von Einsatzkräften, deren Einrückoption den Standort teilt.
  - «Anonym» (Standard, OE-03): Spezialrolle, sonst Einrückoption, sonst «Einsatzkraft» statt Namen; Externe und Rettlinge ohne Namen und Beschreibung; Log mit Pseudonymen.
  - Keine Nachrichten, Gruppen oder aufgebotenen Personen; das Log höchstens 300 Einträge.
  - Nach dem Ende nur noch Typ, Meldung, Alarm- und Endzeit.
- **Web**: Seite `/oeffentlich/{mandant}/{token}` mit Vollbildkarte, Suchgebiet wie in der Einsatz-App (Gewässernetz über die öffentliche Route, ohne Meldungen an den Server), PLS, Kräften, Externen, Rettlingen, Markierungen, Fliessgeschwindigkeit, Fenster «Ansicht» (Grundkarte, Ebenen), Zentrieren auf den PLS und automatischer Übersicht, die beim Verschieben von Hand endet (OE-04). Abfrage alle 5 Sekunden.

## Folgen
- Der Token steht im Link. Wer ihn hat, sieht die Ansicht; das ist gewollt und im Hinweis beim Einschalten erklärt.
- Die öffentliche Seite holt Gewässernetze nicht direkt bei Overpass; fehlt das Netz auf dem Server, zeigt sie den Kreis.
- Offen: Ansicht in der nativen App (Link teilen genügt, die Seite läuft im Browser), Hinweis auf der Seite «Rechtliches».
