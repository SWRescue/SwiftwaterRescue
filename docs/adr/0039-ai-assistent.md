# ADR 0039: AI-Assistent

Status: vorgeschlagen (11.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Die Organisation kann einen AI-Assistenten über einen externen Anbieter einschalten (AI-01 bis AI-09). Er entwirft Texte für den After Action Review, fasst das Einsatzlog und die Lage zusammen, deutet die Statistik und beantwortet freie Fragen zu den Daten einer Ansicht. Die Daten verlassen dabei den Server. Datenschutz, Kosten und Rechte müssen deshalb serverseitig geregelt sein.

## Entscheid
- **Modul `Assistent`** mit Einstellungen, Freigaben, persönlicher Wahl und Nutzungszählung je Organisation (Tabellen im Schema `assistent`). Verwaltung unter `/api/m/{mandant}/verwaltung/assistent` (Recht `cfg_ai`), Nutzung unter `/api/m/{mandant}/assistent` (`modi`, `wahl`, `fragen`).
- **Anbieterneutral über HTTP** (`ISprachmodell`, Umsetzung `Sprachmodell`): OpenAI-kompatible Schnittstelle (`/chat/completions`, damit auch Mistral und eigene Server) oder Anthropic Messages API, beide mit einem einfachen `HttpClient` ohne SDK. Die Adresse geht über `Netzschutz` (keine internen Adressen), die Wartezeit ist einstellbar. Der Schlüssel liegt verschlüsselt über `IGeheimnisschutz` und wird nie zurückgegeben; die Verwaltung sieht nur «gesetzt». In Tests ersetzt ein Ersatz `ISprachmodell`.
- **Daten über Quellen** (`IAssistentquelle` in den Contracts): Jedes Modul liefert die Daten seiner Ansicht selbst und prüft dabei die Rechte wie die Ansicht (das Modul `Einsaetze` liefert `aar`, `log`, `sit` und `stats`). Der Assistent sieht damit nie mehr als die fragende Person.
- **Datenschutz je Einsatztyp** (AI-05): Namen werden vor dem Senden durch «Person n» ersetzt und in der Antwort zurückgesetzt, Koordinaten auf rund 100 m gerundet (beides Standard ein).
  - Der Filter ersetzt nur echte Namen (keine Pseudonyme wie «Einsatzkraft 3»), in einem einzigen Durchgang mit Wortgrenzen, damit Ersetztes nicht nochmals ersetzt wird.
  - In den JSON-Daten werden nur Werte ersetzt, Schlüssel bleiben. Die Daten gehen ohne Escaping von Umlauten an den Anbieter, damit Namen mit Umlauten erkannt werden.
- **Freigabe je Rolle, Funktion und Bereich** (AI-04): Modus Aus, Auf Abruf oder Begleitend; Bereich ist ein Einsatztyp oder `adm` (Verwaltung, ohne Einsatz). Die Person kann für sich höchstens bis zur Freigabe wählen. Freie Fragen (`chat`) kennen kein «Begleitend».
- **Grenzen** (AI-06): Antwortlänge, Anfragen pro Tag gesamt und je Person; die Nutzung zählt Anfragen und Tokens, nie Inhalte. Das Applikationslog hält Test und Fehler fest, ohne Inhalte oder Schlüssel.
- **Rechtliches** (AI-07): Solange der Assistent eingeschaltet ist, führt `IDatenquellen` den Anbieter als Empfänger auf.
- **Web**: Fenster `sw-assistent` in AAR (Entwürfe nur für leere Felder), Einsatzlog, Statistik, «Meine Einsätze» und als Seitenfenster der Lagekarte; Karte «Mein Assistent» in der Übersicht; Verwaltung «AI-Assistent». Ohne Freigabe oder wenn der Assistent nicht bereit ist, bleibt das Fenster unsichtbar (auch im Demo-Modus).

## Folgen
- Neue Funktionen brauchen eine Quelle im zuständigen Modul und einen Schlüssel in `Assistentfunktionen`.
- In `Directory.Packages.props` ist `Microsoft.Bcl.Cryptography` transitiv auf 10.0.16 festgelegt (GHSA-jhxf-6qff-p2jg über `Microsoft.IdentityModel.Tokens`, mit `CentralPackageTransitivePinningEnabled`).
- Offen: konkrete Übungselemente als Vorschlag (AI-09, Quelle `plan`) und der Assistent in der nativen App.
