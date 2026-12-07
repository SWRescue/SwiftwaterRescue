# Etappe 1: Plattform und Identität

Ziel laut Konzept: **Anmeldung und Wechsel zwischen Organisationen**. Umgesetzt in kleinen PRs, je mit Tests.

| Nr. | PR | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Datenbank und Mandanten-Katalog | EF Core mit SQL Server, Migrationen beim Start, Katalog der Mandanten, Mandant aus der Route `/api/t/{mandant}`, globaler Mandantenfilter, Integrationstests mit Testcontainer (ADR 0015) | – (Grundlage; RB-05 entfällt bereits) | in Arbeit |
| 2 | Konto und Anmeldung | Konto mit ASP.NET Core Identity im Katalog, Anmeldung mit Benutzername oder E-Mail, Zugriffstoken (JWT) und Erneuerungstoken je Gerät (Sitzung), Abmelden, Sperre nach Fehlversuchen, Verfall der Sitzungen | KO-01, KO-05, KO-07, KO-08, KO-12, KO-13 | offen |
| 3 | Mitgliedschaft, Benutzerrollen, Rechte | Mitgliedschaft eines Kontos in einem Mandanten, Benutzerrollen mit Rechten, Systemadministrator, Rechte als Policies, Prüfung der Mitgliedschaft bei `/api/t/{mandant}` | BE-01 bis BE-05, BE-08 | offen |
| 4 | Anmeldung und Mandantenwahl im Web | Anmeldeseite, Token-Verwaltung, Wahl der Organisation, Wechsel zwischen Organisationen | KO-01, KO-05 (Web) | offen |
| 5 | Passwort | Passwort ändern und zurücksetzen, Wechsel beim nächsten Anmelden erzwingen, Passwortregeln je Mandant (strengste Regel der Mitgliedschaften) | KO-02, KO-03, KO-10 | offen |
| 6 | Zwei-Faktor-Anmeldung | TOTP mit Wiederherstellungscodes | KO-14 | offen |

Nicht in Etappe 1: Profil mit Einstellungen (KO-04, KO-06, KO-09, KO-11) und die Verwaltung der Personen (BE-06 ff.) kommen mit dem Modul Organisation in Etappe 2.

Offene Frage an den Auftraggeber (bis PR 3): Wer legt **Mandanten** an? Vorschlag: eine eigene Rolle **Plattform-Administration** im Katalog (nicht je Mandant), mit einer kleinen Verwaltung der Plattform. Bis dahin entstehen Mandanten über `Plattform:StartMandanten` in der Konfiguration.
