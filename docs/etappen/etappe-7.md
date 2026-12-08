# Etappe 7: Kommunikation

Ziel laut Konzept: **Alarmierung per E-Mail, Funk**. Übersicht aller Etappen in [README.md](README.md), Entscheide in [ADR 0022](../adr/0022-kommunikation.md).

## Umfang

| Nr. | Teil | Inhalt | Anforderungen | Stand |
|---|---|---|---|---|
| 1 | Durchsagen | Seitenfenster «Funk» mit Sprechtaste je Kanal (gedrückt halten), Liste mit Abspielen und Transkript, Nachsenden ohne Verbindung, Einsatzlog mit Kanal und Dauer | FK-01, FK-06, FK-07, FK-17 | umgesetzt |
| 2 | Kanäle | Verwaltung: Name, aktiv, wer hört und wer spricht (alle, Einsatzleitung, Spezialrollen, Einrückoptionen); Vorgaben «Alle», «Leitung» und je Spezialrolle; Kanäle des Einsatzes durch die Einsatzleitung | FK-02, FK-03 | umgesetzt |
| 3 | Konferenz | LiveKit-Token je Kanal, Beitritt und Verlassen mit leisem Ton, Sprechtaste, Stummschaltung durch die Einsatzleitung mit Einsatzlog | FK-04, FK-14, FK-15 | umgesetzt |
| 4 | Transkription und Aufbewahrung | OpenAI-kompatibler Dienst, je Einsatztyp ein und aus; Aufbewahrung beim Einsatzende | FK-08, FK-09 | umgesetzt |
| 5 | Gäste | Link und QR-Code je Kanal (nur hören oder hören und sprechen), Gastseite ohne Anmeldung, ohne Namen der Einsatzkräfte | FK-10 | umgesetzt |
| 6 | Verwaltung «Konnektivität» | Funk und Konferenz (Medienserver, Transkription mit Tests, Kanäle, Einstellungen je Einsatztyp) und E-Mail-Alarm (Recht `cfg_conn`) | FK-11, EM-08 | umgesetzt |
| 7 | E-Mail-Alarm | IMAP und Webhook, Regeln je Einsatztyp (Absender, Bestätigung, Schlüsselwörter), Koordinaten als PLS, Vermerk bei laufendem Einsatz, Prüfen ohne Alarm, Verlauf | EM-01 bis EM-08 | umgesetzt |
| 8 | Erreichbarkeit | Gerätezustand, Ampel mit Gründen, stiller Test, Probealarm (Rhythmus, Wochentag, Uhrzeit, Gruppen), Verwaltung (Recht `reach`), Hinweis in der Übersicht | ER-02 bis ER-07, ER-09 | umgesetzt |
| 9 | Fälligkeiten | `POST /faelligkeiten` aus offenen Seiten (jede Minute) und Cron-Adresse mit Schlüssel | EM-07, ER-06 | umgesetzt |

## Annahmen zum Umfang (Vorschlag, durch den Auftraggeber änderbar)
- **Funk im Seitenfenster**: Sprechtasten und Konferenzknopf direkt auf der Karte (FK-13, FK-16, FK-18) folgen mit der Überarbeitung der Kartenknöpfe; im Web ist alles im Fenster «Funk» erreichbar.
- **Mithören** (FK-05): Die Einstellung ist da; das automatische Abspielen neuer Durchsagen nacheinander folgt.
- **Native App**: Funk (FK-12) und die Meldung des Gerätezustands (ER-01) kommen mit der nativen Oberfläche; der Server ist bereit (`POST /geraete/zustand`, `/geraete/quittung`).
- **Datenschutz** (ER-08) mit Etappe 9, **stiller Test der Partner** (ER-10) mit Etappe 10.

## Tests
- Einheitstests `Swiftwater.Kommunikation.Tests`: Absender und Schlüsselwörter, Bestätigung, Koordinaten (LV95, LV03, WGS84), Ampel, stiller Test, Versionen, Probealarm über die Sommerzeit und je Rhythmus, LiveKit-Token, Geheimtoken, Kanalrechte, Durchsagen, Aufbewahrung, Lesen der E-Mails.
- Integrationstests `KommunikationTests`: Durchsage hochladen, auflisten und abspielen, falsches Format, Konferenz ohne Medienserver, Gastlinks mit Freigabe je Einsatztyp, Funkverwaltung, E-Mail-Alarm mit Regeln, Prüfen und Webhook, Erreichbarkeit mit Gerät, Test, Quittung und Fälligkeiten.
- Web: `kommunikation.spec.ts` (Dauer, Gastadresse, Uhrzeit des Probealarms, Listen).

## Offen nach Etappe 7
- FK-05 (automatisches Abspielen), FK-12 (native App), FK-13, FK-16, FK-18 (Tasten auf der Karte), ER-01 (Meldung aus der App), ER-08 (Datenschutz, Etappe 9), ER-10 (Partner, Etappe 10).
