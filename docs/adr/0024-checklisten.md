# ADR 0024: Checklisten

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 8b bringt Checklisten für den Einsatz (CL-01 bis CL-11): Vorlagen der Verwaltung, die Teilnehmende je nach Einsatztyp, Spezialrolle und Zeitpunkt (Annehmen, Abfahrt, nach Einsatzende) ausfüllen, mit Mängeln zu einzelnen Punkten. Die Vorlage sieht auch Listen je Fahrzeug und periodische Kontrollen vor; Fahrzeuge gibt es im Neubau aber noch nicht. Listen nach Einsatzende werden ausgefüllt, wenn der Einsatz schon beendet ist und für die Person in der Einsatzansicht nicht mehr sichtbar ist (24 Stunden).

## Entscheid
- **Eigenes Modul `Checklisten`** (Schema `checklisten`) mit Vorlagen, ausgefüllten Listen (Läufen) und Mängeln. Es spricht mit `Einsaetze` und `Organisation` nur über deren Contracts.
- **Lauf als Kopie der Punkte**: Beim ersten Eintrag entsteht ein Lauf je Person, Einsatz und Vorlage mit einer Kopie der Punkte. Spätere Änderungen an der Vorlage verändern ausgefüllte Listen nicht. Ohne Eintrag gibt es keinen Lauf; die Ansicht zeigt dann die Vorlage leer.
- **Zugang** wie im Einsatz: nur Teilnehmende, Funktion `check` am Einsatztyp eingeschaltet, Rolle aus den Einsatzkräften. Nach dem Einsatzende liefert der neue Vertrag `ITeilnahmeVerlauf` des Moduls `Einsaetze` die beendeten Teilnahmen der letzten 30 Tage samt Typ, Rolle und Funktionen; nur Listen «nach Einsatzende» bleiben so lange offen.
- **Vorlagen löschen**: Eine Vorlage mit ausgefüllten Listen wird nur deaktiviert, damit Einsatzlog und spätere AAR sie noch nennen können.
- **Einsatzlog** mit eigener Art je Aktion (`checkliste_mangel`, `checkliste_mangel_zurueck`, `checkliste_erledigt`, `checkliste_geoeffnet`); Werte einzelner Punkte stehen nicht im Log.
- **Einsatzkonfiguration lesen** dürfen auch Personen mit dem Recht «Checklisten verwalten», weil der Dialog Einsatztypen und Spezialrollen zur Auswahl braucht.
- **Fahrzeuge verschoben**: Listen für Fahrzeugarten, periodische Kontrollen, Mängelliste je Fahrzeug und «nicht einsatzbereit» (CL-07 bis CL-09) folgen mit dem Fahrzeugmodul. Ziel und Zeitpunkt sind als Text gespeichert, damit `fahrzeuge` und `periodisch` ohne Umbau dazukommen.

## Folgen
- Die Rolle für eine Liste ist die Spezialrolle zum Zeitpunkt des Ausfüllens; ein Rollenwechsel im Einsatz zeigt andere Listen, bereits ausgefüllte bleiben erhalten.
- AAR, Datenschutzauszug und Anonymisierung (CL-10) kommen mit Etappe 9, die native App und der Demo-Modus (CL-11) später. Offen siehe [etappe-8.md](../etappen/etappe-8.md) und [PARITAET.md](../PARITAET.md).

## Verworfene Alternativen
- **Checklisten im Modul `Einsaetze`**: das Modul ist schon gross; Vorlagen und Mängel (später je Fahrzeug) haben einen eigenen Lebenszyklus.
- **Läufe beim Annehmen anlegen**: erzeugt viele leere Datensätze und braucht einen Haken in der Annahme; das Anlegen beim ersten Eintrag genügt.
- **Sichtbarkeit beendeter Einsätze verlängern**: würde alle Einsatzansichten betreffen; der schmale Vertrag `ITeilnahmeVerlauf` reicht für die Listen nach Einsatzende.
