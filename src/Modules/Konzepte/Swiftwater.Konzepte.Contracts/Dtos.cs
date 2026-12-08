namespace Swiftwater.Konzepte.Contracts;

/// <summary>Element eines Einsatzkonzepts (KZ-03); welche Angaben gelten, hängt von der Art ab.</summary>
/// <param name="Id">Kennung; leer = neu.</param>
/// <param name="Art">posten, markierung, bereich, linie, extern, nachricht oder nachbieten.</param>
/// <param name="Vorausgewaehlt">Beim Laden vorausgewählt.</param>
/// <param name="Name">Bezeichnung (Markierungen, Externe).</param>
/// <param name="Farbe">Farbe als #rrggbb.</param>
/// <param name="Symbol">Einsatzsymbol (Posten, Markierung).</param>
/// <param name="Punkte">[Breite, Länge]: ein Punkt, Linie oder Bereich; Externe optional ein Standort.</param>
/// <param name="Text">Auftrag eines Postens, Beschreibung einer externen Einsatzkraft oder Nachricht.</param>
/// <param name="SpezialrolleId">Posten: Spezialrolle als Auftrag; Externe: Spezialrolle.</param>
/// <param name="RolleSetzen">Posten: zugeteilten Personen die Spezialrolle setzen.</param>
/// <param name="Personen">Posten: zugeteilte Personen.</param>
/// <param name="Gruppen">Posten: zugeteilte Einsatzgruppen; Nachbieten: Einsatzgruppen.</param>
/// <param name="Fahrzeug">Posten: Fahrzeug.</param>
/// <param name="Kuerzel">Externe: Kürzel.</param>
/// <param name="VorlageId">Externe: Vorlage.</param>
public sealed record KonzeptelementDto(
    Guid Id,
    string Art,
    bool Vorausgewaehlt,
    string? Name,
    string? Farbe,
    string? Symbol,
    IReadOnlyList<double[]> Punkte,
    string? Text,
    Guid? SpezialrolleId,
    bool RolleSetzen,
    IReadOnlyList<Guid> Personen,
    IReadOnlyList<Guid> Gruppen,
    string? Fahrzeug,
    string? Kuerzel,
    Guid? VorlageId);

/// <summary>Einsatzkonzept anlegen oder ändern (KZ-01 bis KZ-04).</summary>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Geltung">bereich oder gewaesser.</param>
/// <param name="Bereich">Polygon [Breite, Länge] (Geltung «bereich»).</param>
/// <param name="Linien">Abschnitt entlang des Gewässers (Geltung «gewaesser»).</param>
/// <param name="A">Anfang des Abschnitts.</param>
/// <param name="B">Ende des Abschnitts.</param>
/// <param name="Puffer">Puffer um den Abschnitt in Metern.</param>
/// <param name="Km">Länge des Abschnitts in Kilometern.</param>
/// <param name="Verhalten">aus, hand, vorschlagen, automatisch; leer = wie beim Einsatztyp.</param>
/// <param name="Einsatztypen">Einsatztypen; leer = alle.</param>
/// <param name="Elemente">Elemente.</param>
public sealed record KonzeptAnfrage(
    string Name,
    string? Beschreibung,
    string Geltung,
    IReadOnlyList<double[]>? Bereich,
    IReadOnlyList<IReadOnlyList<double[]>>? Linien,
    double[]? A,
    double[]? B,
    int Puffer,
    double? Km,
    string? Verhalten,
    IReadOnlyList<Guid>? Einsatztypen,
    IReadOnlyList<KonzeptelementDto>? Elemente);

/// <summary>Einsatzkonzept in der Verwaltung.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Daten">Angaben.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="Geladen">In so vielen Einsätzen geladen.</param>
/// <param name="ZuletztGeladen">Zuletzt geladen.</param>
public sealed record KonzeptDto(Guid Id, KonzeptAnfrage Daten, bool Aktiv, int Geladen, DateTimeOffset? ZuletztGeladen);

/// <summary>Verhalten der Einsatzkonzepte bei einem Einsatztyp (KZ-04, KZ-08).</summary>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Name">Name des Typs.</param>
/// <param name="Farbe">Farbe des Typs.</param>
/// <param name="Verhalten">aus, hand, vorschlagen oder automatisch.</param>
/// <param name="Anschluss">Anschlusskonzepte vorschlagen.</param>
/// <param name="Funktion">Funktion «Einsatzkonzepte» beim Typ eingeschaltet.</param>
public sealed record KonzepttypDto(Guid EinsatztypId, string Name, string Farbe, string Verhalten, bool Anschluss, bool Funktion);

/// <summary>Verhalten eines Einsatztyps speichern.</summary>
/// <param name="Verhalten">aus, hand, vorschlagen oder automatisch.</param>
/// <param name="Anschluss">Anschlusskonzepte vorschlagen.</param>
public sealed record KonzepttypAnfrage(string Verhalten, bool Anschluss);

/// <summary>Wählbarer Eintrag im Formular eines Konzepts.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">Farbe oder leer.</param>
public sealed record KonzeptwahlDto(Guid Id, string Name, string? Farbe);

/// <summary>Einsatzkonzepte der Verwaltung mit Verhalten je Typ und Auswahl für das Formular.</summary>
/// <param name="Konzepte">Konzepte in ihrer Reihenfolge.</param>
/// <param name="Typen">Verhalten je Einsatztyp.</param>
/// <param name="Spezialrollen">Aktive Spezialrollen.</param>
/// <param name="Gruppen">Aktive Einsatzgruppen.</param>
/// <param name="Personen">Aktive Personen.</param>
/// <param name="Vorlagen">Aktive Vorlagen für Externe.</param>
/// <param name="EndgueltigLoeschen">Die Person darf geladene Konzepte endgültig löschen (KZ-10).</param>
public sealed record KonzepteVerwaltungDto(
    IReadOnlyList<KonzeptDto> Konzepte,
    IReadOnlyList<KonzepttypDto> Typen,
    IReadOnlyList<KonzeptwahlDto> Spezialrollen,
    IReadOnlyList<KonzeptwahlDto> Gruppen,
    IReadOnlyList<KonzeptwahlDto> Personen,
    IReadOnlyList<KonzeptwahlDto> Vorlagen,
    bool EndgueltigLoeschen);

/// <summary>Konzept aktivieren oder deaktivieren.</summary>
/// <param name="Aktiv">Aktiv.</param>
public sealed record KonzeptAktivAnfrage(bool Aktiv);

/// <summary>Konzept in der Liste verschieben.</summary>
/// <param name="Richtung">-1 = nach oben, 1 = nach unten.</param>
public sealed record KonzeptVerschiebenAnfrage(int Richtung);

/// <summary>Einsatz oder Übung für «Aus Einsatz übernehmen» (KZ-10).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Typname">Einsatztyp.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarmzeit.</param>
/// <param name="Laeuft">Läuft noch.</param>
public sealed record KonzeptquelleDto(Guid Id, string Typname, string Meldung, DateTimeOffset Alarmzeit, bool Laeuft);

/// <summary>Einsatzkonzept im Einsatz (KZ-04 bis KZ-09).</summary>
/// <param name="Id">Konzept.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Zustand">passend, vorschlag, verworfen, geladen oder entfernt; «passend» = nicht geladen, von Hand ladbar.</param>
/// <param name="Trifft">Ein PLS liegt im Geltungsbereich.</param>
/// <param name="Anschluss">Als Anschlusskonzept vorgeschlagen.</param>
/// <param name="Automatisch">Automatisch geladen.</param>
/// <param name="Zeit">Zeit des Vorschlags bzw. Ladens.</param>
/// <param name="Geltung">bereich oder gewaesser.</param>
/// <param name="Bereich">Polygon des Geltungsbereichs.</param>
/// <param name="Linien">Abschnitt entlang des Gewässers.</param>
/// <param name="Puffer">Puffer in Metern.</param>
/// <param name="Elemente">Elemente (nur für die Einsatzleitung).</param>
/// <param name="Geladen">Bereits geladene Elemente.</param>
/// <param name="Offen">Elemente, die noch eine Person auslösen muss.</param>
public sealed record EinsatzkonzeptDto(
    Guid Id,
    string Name,
    string? Beschreibung,
    string Zustand,
    bool Trifft,
    bool Anschluss,
    bool Automatisch,
    DateTimeOffset? Zeit,
    string Geltung,
    IReadOnlyList<double[]> Bereich,
    IReadOnlyList<IReadOnlyList<double[]>> Linien,
    int Puffer,
    IReadOnlyList<KonzeptelementDto> Elemente,
    IReadOnlyList<Guid> Geladen,
    IReadOnlyList<Guid> Offen);

/// <summary>Einsatzkonzepte eines Einsatzes.</summary>
/// <param name="Leitung">Die Person darf Konzepte laden und entfernen.</param>
/// <param name="AnschlussVorschlagen">Anschlusskonzepte beim Einsatztyp eingeschaltet (KZ-08).</param>
/// <param name="Konzepte">Für die Einsatzleitung alle passenden, sonst nur geladene Konzepte.</param>
public sealed record EinsatzkonzepteDto(bool Leitung, bool AnschlussVorschlagen, IReadOnlyList<EinsatzkonzeptDto> Konzepte);

/// <summary>Konzept laden (KZ-05).</summary>
/// <param name="Elemente">Gewählte Elemente; bereits geladene kommen nicht doppelt.</param>
public sealed record KonzeptLadenAnfrage(IReadOnlyList<Guid> Elemente);

/// <summary>Offene Elemente auslösen oder verwerfen (KZ-07).</summary>
/// <param name="Elemente">Offene Elemente.</param>
/// <param name="Ausloesen">true = auslösen, false = verwerfen.</param>
public sealed record KonzeptOffeneAnfrage(IReadOnlyList<Guid> Elemente, bool Ausloesen);
