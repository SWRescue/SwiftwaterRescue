namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Einsatz starten (EI-01, EI-02, EI-14).</summary>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Meldung">Alarmmeldung bzw. Beschreibung.</param>
/// <param name="Alarmzeit">Alarmeingang, wenn nicht jetzt (höchstens 24 Stunden zurück).</param>
/// <param name="Gruppen">Aufgebotene Einsatzgruppen.</param>
/// <param name="Personen">Einzelpersonen, falls der Typ es erlaubt.</param>
/// <param name="Alle">Alle aufbietbaren Personen.</param>
/// <param name="BezugId">Beendeter Einsatz, auf den sich ein Folgeeinsatz bezieht (EI-28).</param>
/// <param name="Aufzeichnen">Aufzeichnung starten (AR-01); leer = Vorauswahl des Einsatztyps.</param>
/// <param name="Partner">Einsatzgruppen von Partnerorganisationen (PO-04); nur wer alle aufbieten darf.</param>
public sealed record EinsatzStartenAnfrage(Guid EinsatztypId, string Meldung, DateTimeOffset? Alarmzeit, IReadOnlyList<Guid>? Gruppen, IReadOnlyList<Guid>? Personen, bool Alle, Guid? BezugId, bool? Aufzeichnen = null, IReadOnlyList<PartnerAuswahl>? Partner = null);

/// <summary>Aufgebotene Einsatzgruppen einer Partnerorganisation (PO-04).</summary>
/// <param name="PartnerId">Vereinbarung mit dem Partner.</param>
/// <param name="Gruppen">Einsatzgruppen beim Partner.</param>
/// <param name="Leitung">Gemeinsame Übung: Personen des Partners in der Übungsleitung, ohne Alarm (PO-10).</param>
public sealed record PartnerAuswahl(Guid PartnerId, IReadOnlyList<Guid> Gruppen, IReadOnlyList<Guid>? Leitung = null);

/// <summary>Was man bei einer Partnerorganisation aufbieten kann (PO-03, PO-04).</summary>
/// <param name="PartnerId">Vereinbarung.</param>
/// <param name="Name">Name des Partners.</param>
/// <param name="Gruppen">Freigegebene Einsatzgruppen; leer, wenn der Typ dort nichts auslöst.</param>
/// <param name="Fehler">Fehlercode, wenn der Partner nicht antwortet oder den Typ nicht zugeordnet hat.</param>
/// <param name="Personen">Aktive Personen beim Partner, nur für gemeinsame Übungen (PO-10).</param>
public sealed record PartnerAufgebotDto(Guid PartnerId, string Name, IReadOnlyList<PartnerGruppeDto> Gruppen, string? Fehler, IReadOnlyList<PartnerPersonDto>? Personen = null);

/// <summary>Aktive Person einer Partnerorganisation (Auswahl der Übungsleitung einer gemeinsamen Übung, PO-10).</summary>
/// <param name="Id">Kennung beim Partner.</param>
/// <param name="Name">Anzeigename.</param>
public sealed record PartnerPersonDto(Guid Id, string Name);

/// <summary>Einsatzgruppe beim Partner.</summary>
/// <param name="Id">Kennung beim Partner.</param>
/// <param name="Name">Name.</param>
/// <param name="Mitglieder">Aktive Mitglieder.</param>
public sealed record PartnerGruppeDto(Guid Id, string Name, int Mitglieder);

/// <summary>Gemeinsamer Einsatz mit Partnerorganisationen (PO-05, PO-09).</summary>
/// <param name="Gastgeber">Diese Organisation hat ihn ausgelöst.</param>
/// <param name="Organisationen">Beteiligte Organisationen ohne die eigene.</param>
/// <param name="Nachrichten">Gemeinsamer Kanal, neuste zuletzt (nur mit Funktion «Nachrichten»).</param>
/// <param name="DarfSchreiben">Darf im gemeinsamen Kanal schreiben.</param>
/// <param name="Beendet">Gemeinsamer Einsatz beendet.</param>
public sealed record GemeinsamDto(bool Gastgeber, IReadOnlyList<GemeinsamOrganisationDto> Organisationen, IReadOnlyList<GemeinsamNachrichtDto> Nachrichten, bool DarfSchreiben, DateTimeOffset? Beendet);

/// <summary>Beteiligte Organisation.</summary>
/// <param name="Name">Name.</param>
/// <param name="Gastgeber">Hat den gemeinsamen Einsatz ausgelöst.</param>
/// <param name="Fehler">Fehlercode der letzten Anfrage (nur beim Gastgeber bekannt).</param>
/// <param name="Beendet">Hat ihren Einsatz beendet.</param>
public sealed record GemeinsamOrganisationDto(string Name, bool Gastgeber, string? Fehler, bool Beendet);

/// <summary>Nachricht im gemeinsamen Kanal.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Organisation">Organisation der sendenden Person.</param>
/// <param name="Name">Sendende Person.</param>
/// <param name="Text">Text.</param>
/// <param name="Zeit">Zeitpunkt.</param>
/// <param name="Eigene">Selbst gesendet.</param>
public sealed record GemeinsamNachrichtDto(Guid Id, string Organisation, string Name, string Text, DateTimeOffset Zeit, bool Eigene);

/// <summary>Nachricht in den gemeinsamen Kanal (PO-09).</summary>
/// <param name="Text">Text.</param>
public sealed record GemeinsamNachrichtAnfrage(string Text);

/// <summary>Einsatzgruppe im Startformular.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Vorausgewaehlt">Beim Typ vorausgewählt.</param>
/// <param name="Mitglieder">Aktive Mitglieder.</param>
/// <param name="Einsatzfaehig">Davon jetzt einsatzfähig (EI-21).</param>
public sealed record AufgebotGruppeDto(Guid Id, string Name, string Farbe, bool Vorausgewaehlt, int Mitglieder, int Einsatzfaehig);

/// <summary>Person im Startformular oder beim Nachbieten (EI-23).</summary>
/// <param name="KontoId">Konto.</param>
/// <param name="Name">Name.</param>
/// <param name="Einsatzfaehig">Jetzt einsatzfähig.</param>
/// <param name="Grund">Grund, falls nicht (Abwesend, Ausgesetzt, Einsatzzeit).</param>
/// <param name="Bis">Bis wann nicht einsatzfähig.</param>
public sealed record AufgebotPersonDto(Guid KontoId, string Name, bool Einsatzfaehig, string? Grund, DateTimeOffset? Bis);

/// <summary>Beendeter Einsatz, auf den sich ein Folgeeinsatz beziehen kann (EI-28).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Typname">Typ.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarmzeit.</param>
public sealed record BezugDto(Guid Id, string Typname, string Meldung, DateTimeOffset Alarmzeit);

/// <summary>Was die Person beim Start eines Typs aufbieten kann.</summary>
/// <param name="Gruppen">Aufbietbare Gruppen.</param>
/// <param name="Personen">Aufbietbare Einzelpersonen (nur bei Typen mit Einzelpersonen).</param>
/// <param name="AlleErlaubt">Darf «Alle aufbietbaren Personen» wählen.</param>
/// <param name="Bezuege">Mögliche Bezüge für Folgeeinsätze.</param>
/// <param name="Bezug">Kein, Optional oder Pflicht.</param>
public sealed record AufgebotOptionenDto(IReadOnlyList<AufgebotGruppeDto> Gruppen, IReadOnlyList<AufgebotPersonDto> Personen, bool AlleErlaubt, IReadOnlyList<BezugDto> Bezuege, string Bezug);

/// <summary>Einsatz in der Liste der laufenden bzw. letzten (EI-34, EI-35).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="EinsatztypId">Typ.</param>
/// <param name="Typname">Name des Typs beim Start.</param>
/// <param name="Typfarbe">Farbe des Typs beim Start (EI-12).</param>
/// <param name="Kategorie">Primaer, Sekundaer oder FreiesEreignis.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarm bzw. Beginn.</param>
/// <param name="Beendet">Ende oder null.</param>
/// <param name="Teilnehmend">Die Person nimmt teil.</param>
/// <param name="Aufgeboten">Die Person ist aufgeboten.</param>
/// <param name="Teilnehmende">Anzahl Teilnehmende, die zählen.</param>
public sealed record EinsatzKurzDto(Guid Id, Guid EinsatztypId, string Typname, string Typfarbe, string Kategorie, string Meldung, DateTimeOffset Alarmzeit, DateTimeOffset? Beendet, bool Teilnehmend, bool Aufgeboten, int Teilnehmende);

/// <summary>Kopf eines Einsatzes.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="EinsatztypId">Typ.</param>
/// <param name="Typname">Typ beim Start.</param>
/// <param name="Typfarbe">Farbe beim Start.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarm bzw. Beginn.</param>
/// <param name="Gestartet">Start im System.</param>
/// <param name="GestartetVon">Konto.</param>
/// <param name="GestartetVonName">Name.</param>
/// <param name="Beendet">Ende.</param>
/// <param name="BezugId">Bezug (EI-28).</param>
/// <param name="AlleAufgeboten">Alle aufbietbaren Personen aufgeboten.</param>
/// <param name="BeitrittFuerAlle">Beitritt für alle erlaubt (EI-17).</param>
/// <param name="Gruppen">Aufgebotene Gruppen.</param>
/// <param name="Personen">Aufgebotene Einzelpersonen.</param>
/// <param name="Aufzeichnung">Zustand der Aufzeichnung: Aus, Laeuft oder Pausiert (AR-02).</param>
public sealed record EinsatzDto(
    Guid Id,
    Guid EinsatztypId,
    string Typname,
    string Typfarbe,
    string Kategorie,
    string Meldung,
    DateTimeOffset Alarmzeit,
    DateTimeOffset Gestartet,
    Guid GestartetVon,
    string GestartetVonName,
    DateTimeOffset? Beendet,
    Guid? BezugId,
    bool AlleAufgeboten,
    bool BeitrittFuerAlle,
    IReadOnlyList<Guid> Gruppen,
    IReadOnlyList<Guid> Personen,
    string Aufzeichnung);

/// <summary>Die eigene Lage im Einsatz.</summary>
/// <param name="Teilnehmend">Nimmt teil.</param>
/// <param name="EinrueckoptionId">Gewählte Einrückoption.</param>
/// <param name="SpezialrolleId">Spezialrolle.</param>
/// <param name="Leitung">Hat Leitungsrechte (EI-10).</param>
/// <param name="NachrichtenSenden">Darf Nachrichten senden (NA-02).</param>
/// <param name="NachrichtenLesen">Darf Nachrichten lesen (NA-03).</param>
/// <param name="AndererEinsatzId">Nimmt an diesem anderen Einsatz teil (EI-36).</param>
/// <param name="GelesenBis">Nachrichten gelesen bis.</param>
/// <param name="KontoId">Eigenes Konto (für den eigenen Status, ST-04).</param>
public sealed record IchImEinsatzDto(bool Teilnehmend, Guid? EinrueckoptionId, Guid? SpezialrolleId, bool Leitung, bool NachrichtenSenden, bool NachrichtenLesen, Guid? AndererEinsatzId, DateTimeOffset? GelesenBis, Guid? KontoId = null);

/// <summary>Teilnehmende Einsatzkraft (EK-02).</summary>
/// <param name="KontoId">Konto.</param>
/// <param name="Name">Name.</param>
/// <param name="EinrueckoptionId">Einrückoption.</param>
/// <param name="SpezialrolleId">Spezialrolle.</param>
/// <param name="Angenommen">Seit.</param>
/// <param name="Leitung">Hat Leitungsrechte.</param>
/// <param name="Breite">Standort.</param>
/// <param name="Laenge">Standort.</param>
/// <param name="StandortZeit">Zeit des Standorts.</param>
/// <param name="Status">Statuscode (ST-01) oder leer, wenn die Funktion aus ist.</param>
/// <param name="StatusSeit">Seit wann.</param>
/// <param name="Ziel">Ziel der Person (ST-03, ST-08) oder leer.</param>
/// <param name="Eta">Erwartetes Eintreffen (ST-05).</param>
/// <param name="EtaQuelle">luftlinie, schaetzung, routing oder manuell.</param>
/// <param name="Telefon">Telefonnummer für den Direktanruf (EK-10), nur wenn die Organisation sie freigibt.</param>
public sealed record EinsatzkraftDto(
    Guid KontoId,
    string Name,
    Guid EinrueckoptionId,
    Guid? SpezialrolleId,
    DateTimeOffset Angenommen,
    bool Leitung,
    double? Breite,
    double? Laenge,
    DateTimeOffset? StandortZeit,
    string? Status = null,
    DateTimeOffset? StatusSeit = null,
    EinsatzzielDto? Ziel = null,
    DateTimeOffset? Eta = null,
    string? EtaQuelle = null,
    string? Telefon = null);

/// <summary>Ziel einer Einsatzkraft (ST-03, ST-08).</summary>
/// <param name="Art">pls, posten, standort, markierung, punkt oder keins.</param>
/// <param name="Id">Markierung oder fester Standort.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Breite">Zuletzt aufgelöste Lage (WGS84).</param>
/// <param name="Laenge">Zuletzt aufgelöste Lage.</param>
/// <param name="Folgeziel">Art des Folgeziels nach dem Stützpunkt.</param>
public sealed record EinsatzzielDto(string Art, Guid? Id, string? Name, double? Breite, double? Laenge, string? Folgeziel);

/// <summary>Status im Einsatz, wie ihn der Einsatztyp anbietet (ST-02).</summary>
/// <param name="Code">Code.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Verfuegbar">Zählt als verfügbar.</param>
/// <param name="System">Systemstatus der Automatik.</param>
public sealed record StatusImEinsatzDto(string Code, string Name, string Farbe, bool Verfuegbar, bool System);

/// <summary>Status setzen oder Eintreffen angeben (ST-05, ST-06).</summary>
/// <param name="KontoId">Andere Person (nur Einsatzleitung) oder leer für sich selbst.</param>
/// <param name="Code">Neuer Status oder leer, um nur die Eintreffzeit anzugeben.</param>
/// <param name="EtaMinuten">«Eintreffen in X min» (0 bis 600) oder leer.</param>
public sealed record StatusSetzenAnfrage(Guid? KontoId, string? Code, int? EtaMinuten);

/// <summary>Neues Ziel (ST-08): Einsatzleitung für alle, die Person selbst nur «punkt» (Navigation) und «keins».</summary>
/// <param name="KontoId">Andere Person oder leer für sich selbst.</param>
/// <param name="Art">pls, posten, standort, markierung, punkt oder keins.</param>
/// <param name="Id">Markierung, Posten oder fester Standort.</param>
/// <param name="Breite">Punkt (WGS84).</param>
/// <param name="Laenge">Punkt (WGS84).</param>
/// <param name="Name">Bezeichnung des Punkts.</param>
public sealed record ZielSetzenAnfrage(Guid? KontoId, string Art, Guid? Id, double? Breite, double? Laenge, string? Name);

/// <summary>Externe Einsatzkraft (EX-01).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="SpezialrolleId">Spezialrolle.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Breite">Standort.</param>
/// <param name="Laenge">Standort.</param>
public sealed record ExterneDto(Guid Id, string Name, string? Beschreibung, Guid? SpezialrolleId, string? Kuerzel, string Farbe, double? Breite, double? Laenge);

/// <summary>Externe erfassen oder ändern; mit Vorlage ergänzt diese leere Angaben.</summary>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="SpezialrolleId">Spezialrolle.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Breite">Standort.</param>
/// <param name="Laenge">Standort.</param>
/// <param name="VorlageId">Vorlage (EX-02).</param>
public sealed record ExterneAnfrage(string? Name, string? Beschreibung, Guid? SpezialrolleId, string? Kuerzel, string? Farbe, double? Breite, double? Laenge, Guid? VorlageId);

/// <summary>Rettling (RE-01).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Nummer">Laufnummer für «Unbekannter Rettling».</param>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Stand">Vermisst, StandortBekannt oder Gerettet.</param>
/// <param name="Breite">Fundort.</param>
/// <param name="Laenge">Fundort.</param>
/// <param name="Gerettet">Zeit der Rettung.</param>
public sealed record RettlingDto(Guid Id, int Nummer, string? Name, string? Beschreibung, string Stand, double? Breite, double? Laenge, DateTimeOffset? Gerettet);

/// <summary>Rettling erfassen oder ändern.</summary>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung.</param>
public sealed record RettlingAnfrage(string? Name, string? Beschreibung);

/// <summary>Nachricht (NA-01).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KontoId">Absender.</param>
/// <param name="Name">Name des Absenders.</param>
/// <param name="Text">Text.</param>
/// <param name="Empfaenger">Empfänger, leer = alle.</param>
/// <param name="Zeit">Zeit.</param>
/// <param name="AnMich">An die lesende Person gerichtet (NA-04).</param>
/// <param name="Breite">Standort beim Senden (NA-05).</param>
/// <param name="Laenge">Standort beim Senden.</param>
public sealed record NachrichtDto(Guid Id, Guid KontoId, string Name, string Text, IReadOnlyList<Guid> Empfaenger, DateTimeOffset Zeit, bool AnMich, double? Breite, double? Laenge);

/// <summary>Nachricht senden.</summary>
/// <param name="Text">Text.</param>
/// <param name="Empfaenger">Empfänger, leer = alle Teilnehmenden.</param>
/// <param name="Breite">Eigener Standort.</param>
/// <param name="Laenge">Eigener Standort.</param>
public sealed record NachrichtAnfrage(string Text, IReadOnlyList<Guid>? Empfaenger, double? Breite, double? Laenge);

/// <summary>Einrückoption im Einsatz.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="StandortTeilen">Standort teilen.</param>
/// <param name="Leitungsrechte">Leitungsrechte.</param>
/// <param name="Zaehlt">Zählt in der Zahl der Einsatzkräfte.</param>
/// <param name="Aktiv">Wählbar.</param>
public sealed record OptionImEinsatzDto(Guid Id, string Name, bool StandortTeilen, bool Leitungsrechte, bool Zaehlt, bool Aktiv);

/// <summary>Spezialrolle im Einsatz.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Leitung">Leitungsrechte.</param>
/// <param name="Aktiv">Wählbar.</param>
/// <param name="Posten">Posten: der Standort beendet das Suchgebiet (SG-08).</param>
public sealed record RolleImEinsatzDto(Guid Id, string Name, string Farbe, bool Leitung, bool Aktiv, bool Posten);

/// <summary>Ganze Lage eines Einsatzes für die Einsatz-App; Teile ausgeschalteter Funktionen sind leer (FU-02).</summary>
/// <param name="Einsatz">Kopf.</param>
/// <param name="Funktionen">Eingeschaltete Funktionen.</param>
/// <param name="Ich">Eigene Lage.</param>
/// <param name="Einrueckoptionen">Einrückoptionen der Kategorie.</param>
/// <param name="Spezialrollen">Spezialrollen der Kategorie.</param>
/// <param name="Einsatzkraefte">Teilnehmende.</param>
/// <param name="Externe">Externe.</param>
/// <param name="Rettlinge">Rettlinge.</param>
/// <param name="Nachrichten">Nachrichten, neuste zuletzt.</param>
/// <param name="Gemeinsam">Gemeinsamer Einsatz mit Partnerorganisationen oder null.</param>
/// <param name="Status">Status zur Auswahl (ST-02), leer wenn die Funktion aus ist.</param>
/// <param name="Anrufen">Knopf «Anrufen» bei den Telefonnummern zeigen (EK-10).</param>
public sealed record EinsatzLageDto(
    EinsatzDto Einsatz,
    IReadOnlyList<string> Funktionen,
    IchImEinsatzDto Ich,
    IReadOnlyList<OptionImEinsatzDto> Einrueckoptionen,
    IReadOnlyList<RolleImEinsatzDto> Spezialrollen,
    IReadOnlyList<EinsatzkraftDto> Einsatzkraefte,
    IReadOnlyList<ExterneDto> Externe,
    IReadOnlyList<RettlingDto> Rettlinge,
    IReadOnlyList<NachrichtDto> Nachrichten,
    GemeinsamDto? Gemeinsam = null,
    IReadOnlyList<StatusImEinsatzDto>? Status = null,
    bool Anrufen = false);

/// <summary>Lage einer Partnerorganisation im gemeinsamen Einsatz (PO-06, PO-07); nur lesend.</summary>
/// <param name="Organisation">Name der Organisation.</param>
/// <param name="Fehler">Fehlercode, wenn sie nicht erreichbar ist; dann sind die Listen leer.</param>
/// <param name="Stand">Zeitpunkt der Abfrage.</param>
/// <param name="Pls">PLS oder leer.</param>
/// <param name="Markierungen">Markierungen, Bereiche und Linien.</param>
/// <param name="Einsatzkraefte">Teilnehmende.</param>
/// <param name="Externe">Externe.</param>
/// <param name="Standorte">Feste Standorte.</param>
public sealed record PartnerlageDto(
    string Organisation,
    string? Fehler,
    DateTimeOffset? Stand,
    PartnerPlsDto? Pls,
    IReadOnlyList<PartnermarkierungDto> Markierungen,
    IReadOnlyList<PartnerkraftDto> Einsatzkraefte,
    IReadOnlyList<PartnerexterneDto> Externe,
    IReadOnlyList<PartnerstandortDto> Standorte);

/// <summary>PLS einer Partnerorganisation.</summary>
/// <param name="Breite">Breite.</param>
/// <param name="Laenge">Länge.</param>
/// <param name="Zeit">Zeit des PLS.</param>
public sealed record PartnerPlsDto(double Breite, double Laenge, DateTimeOffset? Zeit);

/// <summary>Markierung einer Partnerorganisation.</summary>
/// <param name="Id">Kennung beim Partner.</param>
/// <param name="Form">Punkt, Bereich oder Linie.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Symbol">Einsatzsymbol.</param>
/// <param name="Punkte">[Breite, Länge] je Punkt.</param>
public sealed record PartnermarkierungDto(Guid Id, string Form, string Name, string Farbe, string? Symbol, IReadOnlyList<double[]> Punkte);

/// <summary>Einsatzkraft einer Partnerorganisation.</summary>
/// <param name="Id">Kennung beim Partner.</param>
/// <param name="Name">Name.</param>
/// <param name="Rolle">Spezialrolle oder leer.</param>
/// <param name="Farbe">Farbe der Spezialrolle.</param>
/// <param name="Breite">Standort, sofern geteilt.</param>
/// <param name="Laenge">Standort.</param>
/// <param name="StandortZeit">Zeit des Standorts.</param>
public sealed record PartnerkraftDto(Guid Id, string Name, string? Rolle, string? Farbe, double? Breite, double? Laenge, DateTimeOffset? StandortZeit);

/// <summary>Externe einer Partnerorganisation.</summary>
/// <param name="Id">Kennung beim Partner.</param>
/// <param name="Name">Name.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Breite">Standort.</param>
/// <param name="Laenge">Standort.</param>
public sealed record PartnerexterneDto(Guid Id, string Name, string? Kuerzel, string Farbe, double? Breite, double? Laenge);

/// <summary>Fester Standort einer Partnerorganisation.</summary>
/// <param name="Id">Kennung beim Partner.</param>
/// <param name="Name">Name.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Form">Punkt, Bereich oder Linie.</param>
/// <param name="Punkte">[Breite, Länge] je Punkt.</param>
/// <param name="Breite">Bezugspunkt.</param>
/// <param name="Laenge">Bezugspunkt.</param>
public sealed record PartnerstandortDto(Guid Id, string Name, string? Kuerzel, string? Farbe, string Form, IReadOnlyList<double[]> Punkte, double Breite, double Laenge);

/// <summary>Annehmen mit einer Einrückoption (EI-04); bei Teilnahme an einem anderen Einsatz nur mit <paramref name="Wechseln"/> (EI-36).</summary>
/// <param name="EinrueckoptionId">Einrückoption.</param>
/// <param name="Wechseln">Den anderen Einsatz verlassen.</param>
public sealed record AnnehmenAnfrage(Guid EinrueckoptionId, bool Wechseln);

/// <summary>Spezialrolle setzen (leer = keine).</summary>
/// <param name="SpezialrolleId">Rolle.</param>
public sealed record SpezialrolleAnfrage(Guid? SpezialrolleId);

/// <summary>Nachbieten (EI-18).</summary>
/// <param name="Gruppen">Gruppen.</param>
/// <param name="Personen">Personen.</param>
/// <param name="Alle">Alle aufbietbaren Personen.</param>
/// <param name="Partner">Einsatzgruppen von Partnerorganisationen (PO-04).</param>
public sealed record NachbietenAnfrage(IReadOnlyList<Guid>? Gruppen, IReadOnlyList<Guid>? Personen, bool Alle, IReadOnlyList<PartnerAuswahl>? Partner = null);

/// <summary>Beitritt für alle erlauben (EI-17).</summary>
/// <param name="Erlaubt">Erlaubt.</param>
public sealed record BeitrittAnfrage(bool Erlaubt);

/// <summary>Eigener Standort (EK-01).</summary>
/// <param name="Breite">Breite (WGS84), leer = löschen.</param>
/// <param name="Laenge">Länge.</param>
/// <param name="Genauigkeit">Genauigkeit in Metern.</param>
/// <param name="Manuell">Von Hand gesetzt.</param>
/// <param name="AbstandGewaesser">Abstand zum nächsten Gewässer in Metern, vom Gerät berechnet (WZ-04).</param>
/// <param name="Bewegung">Erkannte Bewegung: «fahrzeug», «schnell», «bewegt» (Bewegungssensor), «still» oder leer (WZ-04, TM-02).</param>
public sealed record StandortAnfrage(double? Breite, double? Laenge, double? Genauigkeit, bool Manuell, double? AbstandGewaesser = null, string? Bewegung = null);

/// <summary>Ort setzen oder löschen.</summary>
/// <param name="Breite">Breite.</param>
/// <param name="Laenge">Länge.</param>
public sealed record OrtAnfrage(double? Breite, double? Laenge);

/// <summary>«Gerettet» melden oder zurücknehmen (RE-02).</summary>
/// <param name="Gerettet">Gerettet.</param>
public sealed record GerettetAnfrage(bool Gerettet);

/// <summary>Nachrichten gelesen bis (NA-04).</summary>
/// <param name="Bis">Zeit der neusten gelesenen Nachricht.</param>
public sealed record GelesenAnfrage(DateTimeOffset Bis);

/// <summary>Eintrag im Einsatzlog.</summary>
/// <param name="Id">Laufnummer.</param>
/// <param name="Zeit">Zeit.</param>
/// <param name="KontoId">Auslösende Person.</param>
/// <param name="Person">Name.</param>
/// <param name="Art">Schlüssel, z. B. «annahme».</param>
/// <param name="Daten">Angaben zur Art.</param>
public sealed record EinsatzlogDto(long Id, DateTimeOffset Zeit, Guid? KontoId, string? Person, string Art, IReadOnlyDictionary<string, string> Daten);

/// <summary>Persönlicher Testalarm (EI-42).</summary>
/// <param name="Stufe">Kritisch, Hoch, Normal oder Leise.</param>
/// <param name="VerzoegerungSekunden">Wartezeit bis zum Alarm (0–60 s, leer = sofort); vorher abbrechbar.</param>
public sealed record TestalarmAnfrage(string Stufe, int? VerzoegerungSekunden = null);

/// <summary>Gerät für Push-Nachrichten anmelden.</summary>
/// <param name="Token">Token von Firebase Cloud Messaging.</param>
/// <param name="Plattform">Web, Android oder Ios.</param>
public sealed record PushGeraetAnfrage(string Token, string Plattform);

/// <summary>Öffentliche Konfiguration für Web-Push über Firebase; leer, wenn Push nicht eingerichtet ist.</summary>
/// <param name="Aktiv">Push ist eingerichtet.</param>
/// <param name="Web">Firebase-Konfiguration des Webs (apiKey, projectId, messagingSenderId, appId).</param>
/// <param name="VapidSchluessel">Öffentlicher VAPID-Schlüssel.</param>
public sealed record PushKonfigurationDto(bool Aktiv, IReadOnlyDictionary<string, string> Web, string? VapidSchluessel);

/// <summary>Alarm an die offene App (SignalR) und als Push (EI-03, EI-41).</summary>
/// <param name="Art">alarm, nachricht, ende oder test.</param>
/// <param name="Mandant">Kennung der Organisation.</param>
/// <param name="EinsatzId">Einsatz.</param>
/// <param name="Stufe">Kritisch, Hoch, Normal, Leise oder Keine.</param>
/// <param name="Titel">Titel.</param>
/// <param name="Text">Text.</param>
/// <param name="Farbe">Farbe des Typs.</param>
/// <param name="Ton">Ton der nativen App.</param>
public sealed record MeldungDto(string Art, string Mandant, Guid? EinsatzId, string Stufe, string Titel, string Text, string? Farbe, string? Ton);

/// <summary>Lagebild als PDF erstellen (LO-21).</summary>
/// <param name="Anonym">Nur Spezialrolle bzw. Einrückoption und «Rettling n» statt Namen.</param>
/// <param name="Sprache">Sprache des Dokuments (de, en, fr, it).</param>
/// <param name="Ausschnitt">Aktuelle Kartenansicht [Süd, West, Nord, Ost]; leer = ganzes Einsatzgebiet.</param>
/// <param name="Suchgebiet">Linienzüge des Suchgebiets, wie es das Gerät berechnet hat; Punkte als [Breite, Länge].</param>
public sealed record LagebildPdfAnfrage(bool Anonym, string? Sprache, double[]? Ausschnitt, IReadOnlyList<IReadOnlyList<double[]>>? Suchgebiet);
