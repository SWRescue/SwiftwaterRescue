# Etappe 2: Organisation

Ziel laut Konzept: **Verwaltung der Personen**. Dazu kommen die Plattform-Anforderungen, die nach Etappe 1 offen waren (Entscheid des Auftraggebers vom 07.12.2026: «In Etappe 2 mitnehmen»). Übersicht aller Etappen in [README.md](README.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Modul `Organisation` | Domäne, Anwendung, Persistenz (Mandant und Systemdatenbank), Migrationen, Endpunkte unter `/api/t/{mandant}` (ADR 0017) | Grundlage | umgesetzt |
| 2 | Einsatzgruppen | Name, Farbe (unbenutzte Farbe vorgeschlagen), Mitglieder, «Farbe beim Namen», deaktivieren und löschen, Farbpunkte beim Namen, Aufgebot je Benutzerrolle | EI-13, EI-15, EI-24 | umgesetzt (Wirkung beim Aufbieten mit Etappe 4) |
| 3 | Verfügbarkeit | Abwesend melden und Einsatzfähigkeit aussetzen, regelmässige Einsatzzeiten (bis 20 Regeln, Zürcher Ortszeit), Stand, Verwaltung durch «Abwesenheiten verwalten», Geltung je Organisation wählbar | EI-19, EI-20, EI-21, EI-38, EI-39 | umgesetzt (Wirkung auf den Alarm mit Etappe 4) |
| 4 | Ausbildung | Fähigkeiten mit Gültigkeit, Vorwarnung, Geltung und Pflicht; Ausbildung selbst oder durch die Verwaltung; Stand; Übersicht mit Filter und CSV | AU-01 bis AU-05 | umgesetzt (Hinweis im Menü der Einsatz-App mit Etappe 5) |
| 5 | Kalender | Monatsansicht und Liste: Abwesenheiten (eigene oder alle), Regeln, ablaufende Ausbildungen | EI-40 | teilweise (Einsätze Etappe 4, Übungen Etappe 8) |
| 6 | Personen | Deaktivieren, Reaktivieren, Löschen (nie angemeldet oder «Endgültig löschen»), Karten mit Bild, Status, Rollen und Gruppen, Suche | BE-06, BE-07, BE-09, BE-10 | umgesetzt (Einsatzbezug mit Etappe 4) |
| 7 | Profil | Name, E-Mail, Sprache, Einheit der Geschwindigkeiten, Profilbild, Farbschema, angemeldete Geräte mit Abmelden | KO-04, KO-06, KO-08, KO-09, KO-11, ML-02, FS-02 | umgesetzt im Web (weitere Karten mit ihren Modulen) |
| 8 | Einstellungen und Applog | Vorgabesprache, Einheit, Frist des Applikationslogs; Log mit Stufe und Suche | ML-03, KO-09, VW-06, VW-07 | umgesetzt (weitere Ereignisse mit ihren Modulen) |
| 9 | Plattform | Sicherheits-Header für API und Web; helles und dunkles Farbschema mit Knopf ☀️/🌙 | RB-14, FS-01, FS-02, FS-03 | umgesetzt |

## Entscheide des Auftraggebers (07.12.2026)
- **Abwesenheiten je Konto, wählbar**: Eine Abwesenheit gilt in allen Organisationen der Person oder nur in den gewählten. Die Verwaltung einer Organisation ändert nur Einträge, die ausschliesslich bei ihr gelten (ADR 0017).
- **Offene Plattform-Anforderungen** aus Etappe 1 (RB-14, ML-02, ML-03, FS-01 bis FS-03) kommen in diese Etappe.

## Tests
- Einheitstests `Swiftwater.Organisation.Tests`: Stand der Einsatzfähigkeit (Sommerzeit, über Mitternacht, Einsatzzeit gegen Aussetzen) und Ausbildungsstand.
- Integrationstests `OrganisationTests`: Sicherheits-Header, Gruppen, Abwesenheiten selbst und durch die Verwaltung, Kalender, Regeln, Ausbildung, Deaktivieren und Löschen, Applog, Profil und Sitzungen, Einstellungen.
- Web: Specs für `Aktion` und `FarbschemaService`.

## Offen nach Etappe 2
- Wirkung von Abwesenheiten, Regeln und Aufgebot auf Alarm und Aufgebot (EI-15, EI-19, EI-21, EI-38) sowie Austragen beim Deaktivieren und Prüfung auf Einsatzdaten beim Löschen (BE-06, BE-07): Etappe 4.
- Applog-Ereignisse zu Einsätzen, Push und Skriptfehlern (VW-06): mit diesen Modulen.
- Kalender mit Einsätzen und Übungen (EI-40): Etappe 4 und 8.
- Native App (Profil, Geräte, Sprache, Ausbildung, Regeln): Flutter ab Etappe 5.
- Strenge Content Security Policy für Skripte: mit den Karten (Etappe 5).
