# ADR 0032: Anonymisierung beendeter Einsätze

Status: vorgeschlagen (08.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Personendaten beendeter Einsätze sollen stufenweise anonymisiert werden, von Hand für einzelne oder viele Einsätze und automatisch nach Fristen je Einsatztyp (LO-03, LO-07 bis LO-10). Vor der ersten endgültigen Stufe ist der Einsatz vollständig zu sichern (LO-23), und die Datenschutzerklärung nennt die Fristen (RC-04). Die Daten eines Einsatzes liegen in mehreren Modulen (Einsätze, Funk, Lage, Sicherheit, Dokumente, Checklisten). Der Server hat keinen Cron-Dienst.

## Entscheid
- **Stufen** in fester Reihenfolge: `anzeige`, `sprache`, `replay`, `protokoll`, `freitexte`, `teilnahmen`, `fotos`, `aufzeichnung`. Nur `anzeige` ist umkehrbar (`POST …/aufheben`); sie schreibt Log und Replay beim Lesen um und ändert keine Daten.
- **Abhängigkeiten**: `freitexte` setzt `protokoll` voraus, `teilnahmen` setzt `protokoll` und bei Aufzeichnung `replay` voraus; fehlende Stufen laufen vorher mit. `replay` und `aufzeichnung` gibt es nur mit Aufzeichnung.
- **Pseudonyme ohne Zuordnungstabelle**: Die neue Kennung eines Kontos ist `SHA-256(Einsatz-ID ‖ n)` (erste 16 Bytes). `n` ist die Nummer der Teilnahme in der Reihenfolge der ersten Annahme, `n = 0` steht für Mitglieder ohne Teilnahme («Person»). Bezeichnungen: «Einsatzkraft n», «Rettling n», «Externe n». Weil Pseudonyme auf sich selbst abgebildet werden, darf eine Stufe nach einem Abbruch wiederholt werden.
- **Texte**: bekannte Namen (Konten, Rettlinge, Externe) werden an Wortgrenzen ohne Gross-/Kleinschreibung ersetzt, längste zuerst. `freitexte` ersetzt Freitexte ganz durch «(Text entfernt)».
- **Module**: Jedes Modul mit Einsatzdaten bietet `IEinsatzAnonymisierung` an (SharedKernel) und bekommt einen `Anonymisierungsauftrag` mit Stufe, Pseudonym, Bezeichnung und Textersatz; die Änderungen laufen als `ExecuteUpdate`/`ExecuteDelete` (Hilfe `Anonymisierungshilfe` in der Infrastruktur). Das Modul Einsätze ändert seine Daten zuletzt und vermerkt die Stufe erst dann (`Einsatz.Anonymisiert`). Bricht etwas ab, bleibt die Stufe offen und wird beim nächsten Lauf wiederholt.
- **Sicherung** (`IEinsatzsicherung`, Modul Organisation): vor der ersten endgültigen Stufe, wenn der Einsatztyp sie verlangt (Standard ein) und noch keine besteht; ZIP wie der Datenexport, eingeschränkt auf den Einsatz, mit Konten, Standorten als GeoJSON und Dateien. Schlägt sie fehl, bricht die Anonymisierung mit `anonymisierung.sicherung` ab. Die Sicherung ist nicht Teil des Datenexports der Organisation (`INichtExportiert`) und wird mit dem Einsatzarchiv (9f) zugänglich.
- **Automatisch** über `IFaelligkeit` (`Anonymisierungslauf`) bei Anfragen, höchstens alle 10 Minuten je Organisation und höchstens 20 Stufen je Lauf. Fällig ist eine Stufe, wenn `Ende + Frist ≤ jetzt`; eine leere Frist heisst «nie automatisch». Fehler gehen ins Applikationslog (Warnung) ohne Inhalte.
- **Einstellungen** je Organisation in `Anonymisierungseinstellungen`: Stufen angeboten ja/nein, Fristen je Typ für Einsätze und Übungen (sonst die Vorgaben aus LO-10), Typen ohne Sicherung.
- **«Meine Einsätze»** kennt keine Stufen: ab der ersten Stufe ausser `aufzeichnung` sind Log und Replay dort anonym, auch bei vollständiger Einsicht (LO-16). Die Personenstatistik zählt Einsätze ab `teilnahmen` nicht mehr.
- **Routen** unter `/verwaltung/anonymisierung` mit dem Recht `anon`: `GET`/`PUT ""`, `GET /einsaetze`, `POST /anwenden` (1–1000 Einsätze), `POST /aufheben`. Die Seite «Rechtliches» zeigt die Fristen aktiver Typen.

## Folgen
- Frei eingegebene Hinweise auf Personen (Spitznamen, Telefonnummern) bleiben bis zur Stufe `freitexte` stehen.
- Die Sicherung des After Action Review (LO-11) und die Sperre des AAR (LO-15) sind in ADR 0033 beschrieben.
- Grosse Einsätze werden in einer Anfrage anonymisiert; bei der Masse von Hand kann das bei 1000 Einsätzen lange dauern. Dann ist ein Lauf im Hintergrund nötig.
