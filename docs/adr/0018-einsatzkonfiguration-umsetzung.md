# ADR 0018: Umsetzung der Einsatzkonfiguration und des Migrationswerkzeugs

Status: vorgeschlagen (07.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Etappe 3 bringt das Modul `Einsatzkonfiguration` (Einsatztypen, Funktionen je Typ, Einrückoptionen, Spezialrollen, Vorlagen für Externe, Einstellungen zum Einsatz) und den Beginn des Migrationswerkzeugs (ADR 0012). In der PHP-Version gibt es je Einsatztyp ein eigenes Startrecht `start_<id>`, Funktionen stehen als Liste der ausgeschalteten im Typ, und Konten haben keine E-Mail-Adresse. Der Auftraggeber hat am 07.12.2026 entschieden: Die Migration wird mit **synthetischen Daten** getestet, und Konten aus mehreren Organisationen werden über eine **Liste zur Bestätigung** zusammengeführt.

## Entscheid
- **Daten je Mandant** (`KonfigurationDbContext`, Schema `einsatzkonfiguration`, Mandantenfilter). Beim ersten Zugriff einer Organisation legt das Modul die Vorgaben an (Einsatztypen «Einsatz» und «Übung», zehn Einrückoptionen, acht Spezialrollen, Einstellungen), wie in der PHP-Version.
- **Startrollen statt Startrechte**: Ein Einsatztyp nennt die Benutzerrollen, die ihn starten dürfen. Die Systemadministration darf immer starten. Damit braucht ein neuer Typ kein neues Recht. Für die Auswahl liefert `EinsatzkonfigurationDto` die Benutzerrollen der Organisation mit (Name und ID über `IRollenVerzeichnis`).
- **Funktionen als Liste der ausgeschalteten** (`FunktionenAus`). Eine neue Funktion im Katalog ist damit in allen Typen sofort eingeschaltet (FU-03). Der Katalog ist fest im Code (`Funktionen`); unbekannte Schlüssel werden beim Speichern abgelehnt.
- **Löschen**: Einsatztypen werden weich gelöscht (Kennzeichen), damit spätere Einsatzdaten ihren Typ behalten. Einrückoptionen und Spezialrollen werden nur deaktiviert, Vorlagen für Externe hart gelöscht. Der letzte aktive Einsatztyp und die letzte aktive Einrückoption einer Kategorie bleiben bestehen.
- **Rechte**: `cfg_inc` für Typen, Einrückoptionen, Spezialrollen, Vorlagen und Einstellungen, `cfg_func` für das Speichern der Funktionsmatrix; lesen darf, wer eines der beiden hat. Geprüft wird im Server.
- **Migrationswerkzeug** `tools/Swiftwater.Migration` (`swr-migration`) liest die SQLite-Datei der PHP-Version nur lesend und schreibt ausschliesslich über die Fabriken und Methoden der Domäne. So gelten dieselben Regeln wie in der Anwendung. Es legt nur **neue Organisationen** an und bricht ab, wenn die Kennung schon besteht.
- **Zusammenführen von Konten**: PHP kennt keine E-Mail. `pruefen` schlägt Paare über Anmeldename und Namen vor und schreibt sie in eine CSV-Liste. Nur mit «ja» bestätigte Paare werden zu einem Konto. Vorlage für das zusammengeführte Konto ist das zuletzt benutzte. Kollidiert ein Anmeldename, erhält das Konto `name.kennung`.
- **Passwörter**: bcrypt-Hashes (`$2y$`) aus PHP werden übernommen. Bei der ersten Anmeldung prüft `PasswortHasher` sie und speichert sie neu im Verfahren des Neubaus (`RichtigNeuHashen`).
- **2FA**: Der TOTP-Schlüssel wird übernommen (Base32, verträglich). Wiederherstellungscodes werden nicht übernommen; wer sie braucht, erzeugt neue.
- **Bericht**: Jeder Lauf schreibt einen Bericht (Markdown) mit Anzahlen, Hinweisen (z. B. unbekannte Rechte oder Funktionen, Einstellungen späterer Etappen) und Fehlern.

## Folgen
- Der Einsatz (Etappe 4) prüft das Startrecht über die Startrollen und wendet `FunktionenAus` auf alle Routen an (FU-02).
- Einstellungen und Daten späterer Module (Karten, Symbole, Funk, Fristen der Anonymisierung, Dateien) übernimmt das Werkzeug mit diesen Modulen; bis dahin nennt der Bericht sie als Hinweis.
- Den Lauf gegen echte Daten macht der Auftraggeber selbst; im Repository gibt es nur synthetische Beispieldaten (`beispiel`).

## Verworfene Alternativen
- **Startrecht je Typ wie in PHP**: Die Liste der Rechte würde mit jedem Typ wachsen und die Rechte wären nicht mehr fest im Code.
- **Liste der eingeschalteten Funktionen**: Neue Funktionen wären überall ausgeschaltet (widerspricht FU-03).
- **Automatisches Zusammenführen nach Namen**: Gleichnamige Personen würden zu einem Konto. Deshalb nur mit Bestätigung.
- **Import direkt per SQL**: Umgeht die Regeln der Domäne und muss jede Schemaänderung nachführen.
- **Tests mit Kopien echter Datenbanken**: Personendaten im öffentlichen Repository und in CI-Läufen.
