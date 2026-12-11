namespace Swiftwater.Organisation.Contracts;

/// <summary>Fähigkeit im Katalog (AU-01).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Reihenfolge">Sortierung.</param>
/// <param name="Gueltigkeit">«unbegrenzt», «monate» oder «jahresende».</param>
/// <param name="GueltigkeitWert">Monate bzw. Folgejahre.</param>
/// <param name="VorwarnungTage">Vorwarnung in Tagen.</param>
/// <param name="GiltFuerGruppen">Gilt nur für diese Gruppen; leer = alle.</param>
/// <param name="Pflicht">«nein», «alle» oder «gruppen».</param>
/// <param name="PflichtGruppen">Pflicht für diese Gruppen.</param>
/// <param name="SelbstErfassbar">Personen erfassen ihre eigenen.</param>
/// <param name="Aktiv">Aktiv oder deaktiviert.</param>
/// <param name="AnzahlEintraege">Erfasste Ausbildungen.</param>
public sealed record FaehigkeitDto(
    Guid Id,
    string Name,
    string? Kategorie,
    string? Beschreibung,
    int Reihenfolge,
    string Gueltigkeit,
    int GueltigkeitWert,
    int VorwarnungTage,
    IReadOnlyList<Guid> GiltFuerGruppen,
    string Pflicht,
    IReadOnlyList<Guid> PflichtGruppen,
    bool SelbstErfassbar,
    bool Aktiv,
    int AnzahlEintraege);

/// <summary>Fähigkeit anlegen oder ändern.</summary>
/// <param name="Name">Name.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Reihenfolge">Sortierung.</param>
/// <param name="Gueltigkeit">«unbegrenzt», «monate» oder «jahresende».</param>
/// <param name="GueltigkeitWert">Monate (1–240) bzw. Folgejahre (0–20).</param>
/// <param name="VorwarnungTage">Vorwarnung 0–365 Tage.</param>
/// <param name="GiltFuerGruppen">Gilt nur für diese Gruppen; leer = alle.</param>
/// <param name="Pflicht">«nein», «alle» oder «gruppen».</param>
/// <param name="PflichtGruppen">Pflicht für diese Gruppen.</param>
/// <param name="SelbstErfassbar">Personen erfassen ihre eigenen.</param>
/// <param name="Aktiv">Aktiv.</param>
public sealed record FaehigkeitSpeichernAnfrage(
    string Name,
    string? Kategorie,
    string? Beschreibung,
    int Reihenfolge,
    string Gueltigkeit,
    int GueltigkeitWert,
    int VorwarnungTage,
    IReadOnlyList<Guid>? GiltFuerGruppen,
    string Pflicht,
    IReadOnlyList<Guid>? PflichtGruppen,
    bool SelbstErfassbar,
    bool Aktiv);

/// <summary>Erfasste Ausbildung (AU-02).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KontoId">Person.</param>
/// <param name="FaehigkeitId">Fähigkeit.</param>
/// <param name="Datum">Datum der Ausbildung.</param>
/// <param name="Bemerkung">Bemerkung.</param>
/// <param name="SelbstErfasst">Von der Person selbst erfasst.</param>
/// <param name="ErfasstAm">Zeitpunkt der Erfassung.</param>
public sealed record AusbildungDto(Guid Id, Guid KontoId, Guid FaehigkeitId, DateOnly Datum, string? Bemerkung, bool SelbstErfasst, DateTimeOffset ErfasstAm);

/// <summary>Ausbildung erfassen.</summary>
/// <param name="FaehigkeitId">Fähigkeit.</param>
/// <param name="Datum">Datum der Ausbildung oder Auffrischung.</param>
/// <param name="Bemerkung">Bemerkung, höchstens 500 Zeichen.</param>
public sealed record AusbildungErfassenAnfrage(Guid FaehigkeitId, DateOnly Datum, string? Bemerkung);

/// <summary>Stand einer Person in einer Fähigkeit (AU-03).</summary>
/// <param name="FaehigkeitId">Fähigkeit.</param>
/// <param name="Stand">«gueltig», «laeuft_bald_ab», «abgelaufen», «fehlt» oder «nicht_erfasst».</param>
/// <param name="Pflicht">Pflicht für diese Person.</param>
/// <param name="Datum">Neuste Ausbildung.</param>
/// <param name="Ablauf">Gültig bis und mit; leer = unbegrenzt bzw. nie erfasst.</param>
public sealed record StandDto(Guid FaehigkeitId, string Stand, bool Pflicht, DateOnly? Datum, DateOnly? Ablauf);

/// <summary>Ausbildungen einer Person (AU-04).</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Staende">Stand je Fähigkeit, die für die Person gilt.</param>
/// <param name="Eintraege">Alle Einträge, neuste zuerst.</param>
public sealed record PersonAusbildungDto(Guid KontoId, IReadOnlyList<StandDto> Staende, IReadOnlyList<AusbildungDto> Eintraege);

/// <summary>Eigene Ausbildungen mit den Fähigkeiten.</summary>
/// <param name="Faehigkeiten">Aktive Fähigkeiten, die für die Person gelten.</param>
/// <param name="Person">Stand und Einträge.</param>
public sealed record MeineAusbildungDto(IReadOnlyList<FaehigkeitDto> Faehigkeiten, PersonAusbildungDto Person);

/// <summary>Übersicht Personen × Fähigkeiten (AU-05).</summary>
/// <param name="Faehigkeiten">Alle Fähigkeiten.</param>
/// <param name="Personen">Aktive Personen mit Stand und Einträgen.</param>
public sealed record AusbildungUebersichtDto(IReadOnlyList<FaehigkeitDto> Faehigkeiten, IReadOnlyList<PersonAusbildungDto> Personen);

/// <summary>Ergebnis des Entfernens: gelöscht oder, weil noch Daten daran hängen, deaktiviert.</summary>
/// <param name="Ergebnis">«geloescht» oder «deaktiviert».</param>
public sealed record EntferntDto(string Ergebnis);
