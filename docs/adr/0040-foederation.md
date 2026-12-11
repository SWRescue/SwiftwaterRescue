# ADR 0040: Partnerorganisationen (Föderation)

Status: vorgeschlagen (11.12.2026, Claude); Prüfung durch den Auftraggeber

## Kontext
Organisationen arbeiten bei grossen Einsätzen zusammen (PO-01 bis PO-13). Jede Organisation bleibt eigenständig: eigener Server oder eigener Mandant, eigene Daten, eigene Rechte. [ADR 0006](0006-foederation.md) legt das Modul `Foederation` mit einem Partnerkanal fest, der intern (anderer Mandant derselben Plattform) und extern (andere Instanz über HTTP) dieselben Prüfungen durchläuft. Dieses ADR hält das Protokoll v1 und die Verwaltung fest (Etappe 10d-1); die gemeinsamen Einsätze folgen in 10d-2.

## Entscheid
- **Vereinbarung je Partner** (Tabelle `foederation.Partner`): Name, Art (extern oder intern), Basisadresse und Kennung der Organisation beim Partner, gemeinsamer Schlüssel (extern, verschlüsselt über `IGeheimnisschutz`), Freigaben (alle oder ausgewählte Einsatzgruppen, Zuordnung der Einsatztypen des Partners zu eigenen) und der Stand aus dem letzten Test. Beide Seiten erfassen die Vereinbarung; jede legt selbst fest, was der Partner bei ihr darf (PO-03).
- **Schlüssel**: `swf1_` und 48 Hex-Zeichen. Eine Seite erzeugt ihn («neu»), er steht nur in dieser einen Antwort; die andere trägt ihn ein. Die Kennung des Schlüssels (`kid`) sind die ersten 16 Hex-Zeichen seines SHA-256 und dient nur zum Finden der Vereinbarung. Der Schlüssel geht nie an Geräte, in den Datenschutzauszug oder ins Log.
- **Protokoll v1** (extern): `POST {Adresse}/fed/v1/{Kennung}/{route}` mit JSON, Köpfe `X-Fed-Key` (kid), `X-Fed-Ts` (Unixzeit), `X-Fed-Nonce` (32 Hex) und `X-Fed-Sig` = HMAC-SHA256 hex über `ts\nnonce\nroute\nbody`. Der Empfänger prüft in dieser Reihenfolge Route, Köpfe, Zeitfenster (±120 s, `foederation.zeit`), Vereinbarung über kid (extern, aktiv, mit Schlüssel), Signatur (zeitkonstant, `foederation.abgelehnt`), Einmalwert (`foederation.wiederholt`) und Inhalt. Antwort ist JSON oder ein Problem mit stabilem Code `foederation.*`. Keine Kompatibilität mit dem PHP-Protokoll (`fed.php`).
- **Einmalwerte** (PO-13): Tabelle `foederation.Einmalwerte` mit eindeutigem Index (Mandant, kid, Wert); Einträge älter als zwei Zeitfenster werden beim nächsten Eintrag gelöscht. Ein Wettlauf zweier gleicher Anfragen scheitert am Index.
- **Intern**: Der Kanal öffnet einen neuen Scope mit dem Ziel-Mandanten und ruft dort dieselbe Verarbeitung auf; die Gegenseite muss eine aktive interne Vereinbarung mit der eigenen Kennung haben (`foederation.keine_vereinbarung`). Die Daten gehen als JSON hin und zurück, damit keine Objekte zwischen Mandanten geteilt werden.
- **Routen** als `IPartnerroute` in den Contracts: Jedes Modul kann eigene Routen anbieten und über `IPartnerverzeichnis` an Partner senden. 10d-1 bringt `hello`: Name, Version, aktive Einsatztypen und die dem Partner freigegebenen Einsatzgruppen; mit `rueck:true` ruft der Partner zurück, so prüft «Verbindung testen» beide Richtungen (PO-01).
- **Netz**: Ausgehende Anfragen über `Netzschutz` (keine internen Adressen ausser mit `Foederation:InterneAdressenErlaubt`), Wartezeit `Foederation:WartezeitS` (6 s), Antworten höchstens 2 MB, Anfragen höchstens 1 MB. Adressen nur https (http nur für localhost), ohne Abfrage, Anker oder Zugangsdaten. Die eigene Adresse für Partner steht in `Foederation:EigeneAdresse`.
- **Rechtliches** (PO-12, teilweise): Aktive Partner erscheinen mit Host als Empfänger unter Rechtliches.
- **Verwaltung**: `/api/t/{mandant}/verwaltung/partner` (Recht `cfg_conn`), Web-Seite «Partnerorganisationen».

## Folgen
- Gemeinsame Einsätze (PO-04 bis PO-09), gemeinsame Übungen (PO-10), die native App (PO-11) und der Export der Partner in der Datenübergabe (Rest von PO-12) bauen auf diesem Kanal auf.
- Die Uhren der Server müssen synchron laufen (NTP); sonst meldet der Test `foederation.zeit`.
