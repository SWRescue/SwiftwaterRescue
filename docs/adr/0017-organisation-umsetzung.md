# ADR 0017: Umsetzung der Organisation (Gruppen, Verfügbarkeit, Ausbildung, Applog)

Status: vorgeschlagen (07.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 2 bringt das Modul `Organisation`: Einsatzgruppen, Abwesenheiten und regelmässige Einsatzzeiten, Fähigkeiten und Ausbildung, Einstellungen der Organisation und das Applikationslog. In der PHP-Version gehört jede Person zu genau einer Organisation. Im Neubau hat ein Konto Mitgliedschaften in mehreren Organisationen (ADR 0005). Für Abwesenheiten hat der Auftraggeber am 07.12.2026 entschieden: **je Konto, wählbar**. Eine Abwesenheit gilt in allen Organisationen der Person oder nur in den gewählten.

## Entscheid
- **Gruppen, Fähigkeiten, Ausbildung, Einstellungen** liegen je Mandant (`OrganisationDbContext`, Schema `organisation`, Mandantenfilter). Personen sind über die Konto-ID verknüpft; Namen und Status liefert das Modul `Identitaet` über `IMitgliederVerzeichnis` (Contracts).
- **Abwesenheiten und Einsatzzeitregeln** liegen je Konto in der Systemdatenbank (`VerfuegbarkeitDbContext`, `[Mandantenuebergreifend]`). Jeder Eintrag nennt die Organisationen, in denen er gilt; leer heisst «in allen, auch in künftigen».
- **Verwaltung fremder Einträge**: Mit dem Recht «Abwesenheiten verwalten» in Organisation A ändert man nur Einträge, die **ausschliesslich in A** gelten. Was die Person für mehrere Organisationen erfasst hat, zeigt A an (🔒), ändern kann es nur die Person selbst. Neue Einträge der Verwaltung gelten nur in A. So ändert A nie die Verfügbarkeit in B.
- **Sichtbarkeit**: A sieht Art, Zeitraum und Bemerkung eines Eintrags, der in A gilt, aber nicht, in welchen anderen Organisationen er sonst noch gilt (die Liste der Organisationen enthält für die Verwaltung nur A, «in allen» bleibt leer). Ein Änderungsversuch endet mit `verfuegbarkeit.andere_organisation`.
- **Stand der Einsatzfähigkeit** (EI-19, EI-38) rechnet ein reiner Domänendienst (`Einsatzfaehigkeit`) aus Abwesenheiten und Regeln in Zürcher Ortszeit (Sommerzeit über `TimeZoneInfo`, Regeln über Mitternacht). Etappe 4 nutzt ihn für Alarm und Aufgebot.
- **Ausbildung**: Es gilt der neuste Eintrag je Person und Fähigkeit; Stand und Ablauf rechnet `Ausbildungsstand`. Fähigkeiten mit Einträgen werden deaktiviert statt gelöscht; mit «Endgültig löschen» auch gelöscht (BE-13).
- **Applikationslog** je Mandant (`ApplogDbContext`). Geschrieben wird über `IApplog` (Contracts), auch aus anderen Modulen. Ein Fehler beim Schreiben bricht die Anfrage nicht ab. Alte Einträge werden beim Schreiben gelöscht, höchstens einmal je Stunde und Mandant, nach der Frist der Organisation (VW-07). Anmeldungen haben keinen Mandanten und stehen nur im technischen Log des Servers.
- **Personen deaktivieren** setzt die Mitgliedschaft auf «deaktiviert» und beendet alle Sitzungen des Kontos, wenn es in keiner anderen Organisation mehr aktiv ist. Sonst enden nur Zugriffe auf A, weil die Rechte je Anfrage geladen werden. **Löschen** entfernt die Mitgliedschaft und die Daten in A (Gruppen, Ausbildung, nur in A geltende Abwesenheiten und Regeln). Das Konto bleibt, solange es weitere Mitgliedschaften hat.
- **Sicherheits-Header** (RB-14) setzt die Middleware `SicherheitsHeader` für jede Antwort der API, also auch unter IIS. Das Web auf Azure Static Web Apps setzt sie über `staticwebapp.config.json`. Eine strenge Content Security Policy für Skripte folgt, sobald Karten und Bibliotheken feststehen (Etappe 5); bis dahin gilt nur `frame-ancestors 'none'`.
- **Farbschema** (FS-02) nur im Browser (`localStorage`), Sprache und Einheit am Konto (ML-02, KO-09).

## Folgen
- Abfragen über Organisationen hinweg, etwa der Kalender oder die eigene Verfügbarkeit, lesen die Systemdatenbank. Bei getrennten Datenbanken je Mandant (ADR 0004) bleibt das eine Verbindung.
- Wer in A abwesend ist, weil er es «in allen» erfasst hat, ist es auch in einer später beigetretenen Organisation. Das ist gewollt.
- Etappe 4 muss beim Löschen einer Person prüfen, ob sie in Einsatz- oder Übungsdaten vorkommt (BE-07). Bis dahin gibt es keine solchen Daten.

## Verworfene Alternativen
- **Abwesenheiten je Mandant**: Wer in drei Organisationen ist, müsste jede Ferienabwesenheit dreimal erfassen.
- **Abwesenheiten nur je Konto, immer überall**: Ein Pikett in einer Organisation ist keine Abwesenheit in einer anderen; deshalb wählbar.
- **Verwaltung darf alle Einträge ändern**: A könnte so die Verfügbarkeit in B ändern.
