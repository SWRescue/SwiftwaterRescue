namespace Swiftwater.Umwelt.Contracts;

/// <summary>Messstation mit aktuellen Werten (PA-01, PA-02).</summary>
/// <param name="Id">Stationsnummer des BAFU.</param>
/// <param name="Name">Ort der Station.</param>
/// <param name="Gewaesser">Gewässer, leer wenn unbekannt.</param>
/// <param name="See">Station an einem See.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Abfluss">m³/s.</param>
/// <param name="PegelMeereshoehe">Pegel in m ü. M.</param>
/// <param name="Pegel">Pegel in m über dem Nullpunkt.</param>
/// <param name="Temperatur">Wassertemperatur in °C.</param>
/// <param name="Gefahrenstufe">1 bis 5.</param>
/// <param name="Einordnung">Einordnung des BAFU (Deutsch).</param>
/// <param name="Messzeit">Jüngste Messung.</param>
/// <param name="DistanzM">Distanz zum nächsten Bezugspunkt in m, nur bei Stationen eines Einsatzes.</param>
public sealed record MessstationDto(
    string Id,
    string Name,
    string Gewaesser,
    bool See,
    double Breite,
    double Laenge,
    double? Abfluss,
    double? PegelMeereshoehe,
    double? Pegel,
    double? Temperatur,
    int? Gefahrenstufe,
    string? Einordnung,
    DateTimeOffset? Messzeit,
    double? DistanzM);

/// <summary>Alle Messstationen (Karte, Auswahl der persönlichen Stationen).</summary>
/// <param name="Stationen">Stationen mit ihren aktuellen Werten.</param>
/// <param name="Abgerufen">Letzter erfolgreicher Abruf.</param>
/// <param name="Erreichbar">Die Quellen haben zuletzt geantwortet.</param>
/// <param name="Meine">Persönliche Stationen der angemeldeten Person (PA-07).</param>
public sealed record MessstationenDto(IReadOnlyList<MessstationDto> Stationen, DateTimeOffset? Abgerufen, bool Erreichbar, IReadOnlyList<string> Meine);

/// <summary>Werte einer Station zu Beginn oder am Ende des Einsatzes (PA-06).</summary>
public sealed record EinsatzmessungDto(string Phase, DateTimeOffset Zeit, string StationId, string Name, double DistanzM,
    double? Abfluss, double? PegelMeereshoehe, double? Pegel, double? Temperatur, int? Gefahrenstufe, DateTimeOffset? Messzeit);

/// <summary>Messstationen eines Einsatzes: die nächsten zu den PLS und die festgehaltenen Werte.</summary>
public sealed record EinsatzMessstationenDto(IReadOnlyList<MessstationDto> Stationen, IReadOnlyList<EinsatzmessungDto> Protokoll, DateTimeOffset? Abgerufen, bool Erreichbar);

/// <summary>Einstellungen «Pegel und Abfluss» (PA-05).</summary>
/// <param name="UmkreisKm">Umkreis um jeden PLS (1 bis 100 km).</param>
/// <param name="Anzahl">Stationen je PLS (1 bis 10).</param>
/// <param name="Seen">Auch Stationen an Seen.</param>
public sealed record UmwelteinstellungenDto(int UmkreisKm, int Anzahl, bool Seen);

/// <summary>Stand einer Datenquelle (PA-08).</summary>
public sealed record QuellenstandDto(string Quelle, bool Eingeschaltet, bool Erreichbar, DateTimeOffset? Versucht, DateTimeOffset? Erfolgreich, int Stationen, int Werte, int Millisekunden, string? Fehler);

/// <summary>Persönliche Messstationen.</summary>
public sealed record MeineStationenAnfrage(IReadOnlyList<string> Stationen);
