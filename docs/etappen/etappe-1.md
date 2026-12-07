# Etappe 1: Plattform und Identität

Ziel laut Konzept: **Anmeldung und Wechsel zwischen Organisationen**. Umgesetzt in PR #11. Übersicht aller Etappen in [README.md](README.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Datenbank und Mandanten-Katalog | EF Core mit SQL Server, Migrationen beim Start, Katalog der Mandanten, Mandant aus der Route `/api/t/{mandant}`, globaler Mandantenfilter, Testcontainer (ADR 0015) | Grundlage | umgesetzt |
| 2 | Konto und Anmeldung | Modul `Identitaet`: Konto, Anmeldung mit Anmeldename oder E-Mail, Zugriffstoken (JWT) und Erneuerungstoken je Sitzung, Abmelden, Bremsen gegen Fehlversuche, Verfall der Sitzungen (ADR 0016) | KO-01, KO-05, KO-07, KO-08, KO-12, KO-13 | umgesetzt |
| 3 | Mitgliedschaft, Benutzerrollen, Rechte | Mitgliedschaft und Einladung, Benutzerrollen mit den 32 Rechten der PHP-Version, Systemadministrator, Rechte als Policies `Recht:<schlüssel>`, Plattform-Administration | BE-01 bis BE-05, BE-08 | umgesetzt |
| 4 | Web | Anmeldung, Sitzung mit Erneuerung über mehrere Tabs, Wahl der Organisation, Konto, Personen, Rollen, Passwortregeln, Plattform-Verwaltung | KO-01, KO-05 (Web) | umgesetzt |
| 5 | Passwort | Ändern (meldet andere Geräte ab), Zurücksetzen durch die Verwaltung und per E-Mail-Link, Wechsel beim nächsten Anmelden, Passwortregeln je Organisation (strengste Regel gilt) | KO-02, KO-03, KO-10 | umgesetzt |
| 6 | Zwei-Faktor-Anmeldung | TOTP mit QR-Code und 10 Wiederherstellungscodes, Pflicht je Organisation, Zurücksetzen durch die Verwaltung | KO-14 | umgesetzt |

## Entscheide des Auftraggebers (07.12.2026)
- **Organisationen** legt die Plattform-Administration an (Seite «Plattform»); das erste Konto kommt aus `Identitaet:StartKonten`.
- **Passwort zurücksetzen**: jede Person mit «Benutzer verwalten» und per E-Mail («Passwort vergessen»).
- **Anmeldung** mit Anmeldename oder E-Mail-Adresse.
- **Zwei-Faktor-Anmeldung** freiwillig; eine Organisation kann sie verlangen; die Verwaltung kann sie für eine Person zurücksetzen. Abweichung von KO-14 (PHP: Verwaltung kann das Einrichten ausschalten).

Technische Entscheide und Restrisiken in [ADR 0016](../adr/0016-identitaet-umsetzung.md).

## Offen nach Etappe 1
- **KO-08**: Liste der angemeldeten Geräte im Profil (mit Abmelden einzeln) folgt mit dem Profil in Etappe 2; die Sitzungen je Gerät sind vorhanden.
- **KO-14**: Zwei-Faktor-Anmeldung in der nativen App folgt mit der Flutter-Umstellung (Etappe 5).
- **BE-09**: Benutzerkarten mit Status-Chips und Profilbild folgen mit der Personenverwaltung (Etappe 2); Liste mit letzter Anmeldung, Passwort- und 2FA-Status ist vorhanden.
- Profil und Einstellungen (KO-04, KO-06, KO-09, KO-11), Deaktivieren und Löschen von Personen (BE-06, BE-07) und die weiteren BE-Anforderungen: Etappe 2.
- Sicherheits-Header mit Content Security Policy (RB-14).
