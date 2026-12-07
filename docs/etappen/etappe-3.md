# Etappe 3: Einsatzkonfiguration und Beginn Migrationswerkzeug

Ziel laut Konzept: **Einsatztypen einstellbar, erste Migration einer echten Organisation**. Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0018](../adr/0018-einsatzkonfiguration-umsetzung.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Modul `Einsatzkonfiguration` | Domäne, Anwendung, Persistenz je Mandant, Migration, Endpunkte unter `/api/t/{mandant}`, Vorgaben beim ersten Zugriff | Grundlage | umgesetzt |
| 2 | Einsatztypen | Name, Farbe, Alarmstufe und Ton, Startrollen, Gruppen (ausgeschlossen, vorausgewählt), Übungsmodus, Kopieren aus einer Vorlage, Reihenfolge, deaktivieren und löschen | EI-03, EI-13, EI-15 | umgesetzt (Wirkung beim Alarm mit Etappe 4) |
| 3 | Funktionen je Typ | Matrix Funktion × Einsatztyp, neue Funktionen eingeschaltet | FU-01, FU-02, FU-03 | umgesetzt (Wirkung im laufenden Einsatz mit Etappe 4) |
| 4 | Einrückoptionen und Spezialrollen | je Kategorie (Primär, Sekundär, freies Ereignis); Standort teilen, Leitungsrechte, Zählung, Posten, Nachrichten, Funk | EI-04, EI-05, EI-09 | umgesetzt (Wirkung mit Etappe 4) |
| 5 | Vorlagen für Externe | Name, Beschreibung, Spezialrolle, Kürzel, Farbe, optional Standort | EX-02 | umgesetzt (Einsatz mit Etappe 4) |
| 6 | Einstellungen zum Einsatz | Standardton, Nachrichten ohne Rolle, alle Nachrichten lesen | EI-24 | umgesetzt (Wirkung mit Etappe 4) |
| 7 | Migrationswerkzeug | `tools/Swiftwater.Migration`: Konten (bcrypt, TOTP, Bild), Mitgliedschaften, Benutzerrollen und Zuweisungen, Gruppen, Fähigkeiten und Ausbildung, Abwesenheiten, Einstellungen, Einsatzkonfiguration; Zusammenführen über bestätigte Liste; Bericht | ADR 0012 | umgesetzt (Lauf gegen echte Daten durch den Auftraggeber) |

## Entscheide des Auftraggebers (07.12.2026)
- **Synthetische Daten** zum Testen der Migration. Echte Datenbanken kommen nicht ins Repository; den Lauf gegen eine Kopie macht der Auftraggeber (Anleitung in [BETRIEB.md](../BETRIEB.md#migration-aus-der-php-version)).
- **Liste zur Bestätigung** beim Zusammenführen von Konten aus mehreren Organisationen. Die PHP-Version hat keine E-Mail-Adressen, deshalb werden Paare über Anmeldename und Namen vorgeschlagen.

## Tests
- Einheitstests `Swiftwater.Einsatzkonfiguration.Tests`: Regeln der Domäne (Angaben, Bezug und Alarmstufen je Kategorie, Funktionen, Vorauswahl der Gruppen, Löschen, Startwerte wie in PHP, Standort der Vorlagen).
- Integrationstests `EinsatzkonfigurationTests`: Startwerte und Rechte, Typ aus Vorlage mit Startrolle, Funktionen mit eigenem Recht, letzte Einrückoption je Kategorie, Spezialrollen und Vorlagen, Einstellungen.
- Integrationstest `MigrationTests`: zwei Beispieldatenbanken, eine bestätigte Person, Anmeldung mit altem bcrypt-Passwort, Sprache, Einsatztypen mit Startrollen und Funktionen, zweiter Lauf bricht ab.
- Web: Spec für die Funktionsmatrix.

## Offen nach Etappe 3
- Wirkung der Konfiguration auf Alarm, Annehmen und den laufenden Einsatz (EI-03 bis EI-05, EI-09, FU-02), Startrecht über Startrollen, kein Löschen während eines laufenden Einsatzes: Etappe 4.
- Karten und Symbole je Typ (`map_off`, `map_def`, `sym`): Etappe 5.
- Funk, Fristen der Anonymisierung und Dateien: mit ihren Modulen; das Migrationswerkzeug wächst mit.
- Wiederherstellungscodes der Zwei-Faktor-Anmeldung werden nicht übernommen.
