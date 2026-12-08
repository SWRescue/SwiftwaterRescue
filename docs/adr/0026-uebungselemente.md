# ADR 0026: Übungselemente

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Mit Übungselementen bereitet die Verwaltung den Ablauf einer Übung vor (UE-02, UE-03). Es gibt fünf Arten: PLS, neuer Rettling, Sichtung, neue externe Einsatzkraft und Entfernen einer externen Einsatzkraft. Jedes Element hat einen Standort, bei Bedarf einen PLS-Zeitpunkt und eine Meldung. Die Übungsleitung gibt es von Hand frei, oder es wird eine bestimmte Anzahl Minuten nach dem Start automatisch freigegeben. Vorher sieht es niemand ausser der Übungsleitung. Bei der Freigabe geht die Meldung als Nachricht an alle.

## Entscheid
- **Elemente gehören zur Planung** (Tabelle `planungen.Elemente`) und werden mit ihr kopiert und zurückgesetzt. Bezüge zeigen auf andere Elemente derselben Planung: eine Sichtung auf einen Rettling (ohne Bezug legt sie einen neuen an), «Externe entfernen» auf eine externe Einsatzkraft. Beim Kopieren werden die Bezüge auf die neuen Ids umgeschrieben. Freigegebene oder referenzierte Elemente sind gesperrt. Pro Planung gibt es höchstens 100 Elemente.
- **Unsichtbar bis zur Freigabe ohne Sonderregeln**: Solange ein Element nicht freigegeben ist, existiert es nur im Modul `Planungen`. Bei der Freigabe legt das Modul die Objekte über Contracts im Einsatz an:
  - Rettling, externe Einsatzkraft, Entfernen und Nachricht über den neuen Vertrag `IUebungsablauf` (`Einsaetze`).
  - PLS mit Zeitpunkt über `IEinsatzorte.UebungsPlsAsync` (`Lage`).
  Ab dann gelten die normalen Sichtbarkeitsregeln des Einsatzes.
- **Automatische Freigabe beim Abfragen des Übungsstands** (`GET /einsaetze/{id}/uebung`). Wie bei der alten App und bei der Totmann-Prüfung (ADR 0021) ist kein Hintergrunddienst nötig: Die Lagekarte fragt alle 15 Sekunden ab. Fällige Elemente werden freigegeben, solange der Einsatz läuft. Die Antwort mit allen Elementen bekommt nur die Übungsleitung; andere erfahren nur, dass es eine Übung ist.
- **Doppelte Freigabe verhindert ein Concurrency-Token** auf `Freigegeben`: Wer die Freigabe zuerst speichert, führt sie aus. Schlägt die Ausführung fehl, wird das Element wieder zurückgesetzt. Eine Sichtung oder ein Entfernen geht erst, wenn das Bezugselement freigegeben ist (`planungen.bezug_offen`).
- **PLS-Zeitpunkt**: Der Vorlauf in Minuten vor der Freigabe ist vorbereitet. Ohne Vorlauf gibt die Übungsleitung bei der Freigabe einen Zeitpunkt oder Minuten an, sonst gilt die Freigabezeit. Der Zeitpunkt darf nicht in der Zukunft liegen und höchstens 24 Stunden zurück.
- **Absender der Meldung** ist die freigebende Person bzw. bei automatischer Freigabe die erste Person der Übungsleitung. Die Meldung geht nur, wenn die Funktion «Nachrichten» beim Typ eingeschaltet ist.
- **Standort im Formular** als Koordinatenpaar (z. B. aus einem Kartendienst kopiert). Die Karte der Übungsleitung zeigt die Vorschau.

## Folgen
- Neue Abhängigkeit `Planungen.Application` → `Lage.Contracts`.
- Eine Kartenauswahl des Standorts im Verwaltungsformular und die native App folgen später.

## Verworfene Alternativen
- **Hintergrunddienst mit Zeitplan**: Er wäre auf dem Zielhosting und bei mehreren Instanzen aufwendiger. Ohne offene Lagekarte gibt es niemanden, der etwas sehen würde.
- **Elemente vorab im Einsatz anlegen und ausblenden**: Jede Abfrage im Einsatz bräuchte dafür Sonderregeln, und das Risiko, dass ein Element zu früh sichtbar wird, steigt.
