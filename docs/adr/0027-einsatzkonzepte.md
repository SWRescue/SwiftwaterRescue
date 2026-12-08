# ADR 0027: Einsatzkonzepte

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Einsatzkonzepte sind vorbereitete Lagen für einen Gewässerabschnitt (KZ-01 bis KZ-11). Dazu gehören Posten mit Auftrag und Zuteilung, Markierungen, Bereiche, Linien, externe Einsatzkräfte, eine Nachricht an alle und das Nachbieten von Einsatzgruppen. Liegt ein PLS im Geltungsbereich, schlägt die App das Konzept der Einsatzleitung vor oder lädt es automatisch. Das hängt vom Verhalten des Konzepts bzw. des Einsatztyps ab. Was eine Person betrifft (Nachrichten, Zuteilungen, Nachbieten), löst immer eine Person aus. Ein geladenes Konzept lässt sich wieder entfernen.

## Entscheid
- **Eigenes Modul `Konzepte`** (Schema `konzepte`) mit drei Tabellen:
  - `Konzepte`: Daten, Elemente und Geltungsbereich als JSON-Spalten.
  - `Ladungen`: Stand eines Konzepts je Einsatz.
  - `Typverhalten`: Verhalten und Anschlussvorschläge je Einsatztyp.

  Das Modul greift nur über Contracts auf andere Module zu:
  - `Lage` über `IKonzeptlage`: Markierungen mit Herkunft anlegen und entfernen, PLS abfragen.
  - `Einsaetze` über `IUebungsablauf`: Externe, Nachrichten, Spezialrolle, Nachbieten.
  - `Organisation` und `Einsatzkonfiguration`: Auswahllisten und Prüfung der Verweise.
- **Geladene Elemente sind gewöhnliche Objekte des Einsatzes** (KZ-06). Markierungen erhalten nur die Herkunft (`KonzeptId`, `KonzeptElementId`, `AuftragRolleId`, Migration `Konzeptherkunft` im Modul `Lage`). Log, Replay, öffentliche Ansicht und Rechte gelten unverändert. Beim Entfernen löscht `Lage` die Markierungen mit dieser `KonzeptId`. Externe entfernt das Modul über die gespeicherten Objekt-Ids der Ladung. Nachrichten und Nachbieten bleiben (KZ-09).
- **Ein Datensatz je Einsatz und Konzept** (eindeutiger Index `TenantId, EinsatzId, KonzeptId`) mit dem Zustand Vorschlag, Verworfen, Geladen oder Entfernt. So wird ein Konzept je Einsatz höchstens einmal vorgeschlagen (KZ-04). Laden, Auslösen und Entfernen beanspruchen den Datensatz zuerst über ein Concurrency-Token (`Version`) und führen erst danach aus. Bei gleichzeitigen Klicks gewinnt die erste Person, die anderen erhalten `konzepte.gleichzeitig`.
- **Automatisches Laden und Vorschläge beim Abfragen** (`GET /einsaetze/{id}/konzepte`), wie bei Übungselementen und Totmann (ADR 0021, 0026). Die Lagekarte fragt alle 15 Sekunden ab, ein Hintergrunddienst ist nicht nötig. Beim automatischen Laden kommen nur Objekte ohne Personenbezug. Nachrichten, Zuteilungen und Nachbieten bleiben in `Offen`, bis die Einsatzleitung sie auslöst oder verwirft (KZ-07). Zugeteilte Personen erhalten den Auftrag als Nachricht, sobald sie im Einsatz sind, auch wenn sie später annehmen.
- **Geltungsbereich als Polygon oder als Abschnitt mit Puffer** (KZ-02). Den Abschnitt A–B berechnet der Browser der Verwaltung beim Speichern über das Gewässernetz. Er nutzt dieselben Funktionen wie Suchgebiet und Flussdistanz (`graph`, `fangen`, `flussweg`). Der Server speichert die Linien und prüft nur noch den Abstand. Das hält den Server frei von Geodaten-Abfragen und liefert auf allen Geräten dasselbe Ergebnis.
- **Anschlusskonzepte berechnet die Karte** (KZ-08). Das Suchgebiet entsteht ohnehin nur im Browser. Erreicht es einen weiteren Geltungsbereich, meldet die Karte der Einsatzleitung das Konzept mit `POST …/anschluss`. Der Server legt einen Vorschlag an, nie eine Ladung, und je Einsatz höchstens einmal.
- **Standardverhalten**: «Vorschlagen» bzw. «Nur von Hand» bei Einsatztypen mit Planungen (Übungen), je Typ und je Konzept überschreibbar.
- **Löschen** (KZ-10): Ein Konzept, das nie geladen wurde, lässt sich löschen. Geladene Konzepte nur mit dem Recht `purge`, sonst nur deaktivieren.

## Folgen
- Neue Abhängigkeiten `Konzepte.Application` → `Lage.Contracts`, `Einsaetze.Contracts`, `Organisation.Contracts`, `Einsatzkonfiguration.Contracts`.
- Nicht umgesetzt sind die Elemente Dokumente, Flusssperre, Funkkanäle, Helikopter und Aufzeichnung (KZ-03). Ebenso fehlen die native App und der Demo-Modus (KZ-11).

## Verworfene Alternativen
- **Abschnitt auf dem Server berechnen**: Der Server bräuchte das Gewässernetz beim Speichern, und die Verwaltung sähe das Ergebnis erst danach.
- **Eigene Objektarten für Konzeptelemente in der Lage**: Jede Anzeige, das Replay und die öffentliche Ansicht bräuchten Sonderfälle.
- **Anschluss auf dem Server prüfen**: Dafür müsste der Server das Suchgebiet mit Fliessgeschwindigkeit, Sperren und Gewässernetz nachrechnen.
