using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Contracts;

/// <summary>Ausschnitt: Umkreis (Radius in Metern um Breite/Länge) oder Rechteck (Süd, West, Nord, Ost).</summary>
public sealed record AusschnittAnfrage(double? Radius, double? Breite, double? Laenge, double? Sued, double? West, double? Nord, double? Ost);

/// <summary>Wasserlauf wie bei Overpass: Knoten-IDs und Punkte ([Breite, Länge]) gleich lang; Art river, stream oder canal.</summary>
public sealed record GewaesserwegDto(long Id, IReadOnlyList<long> Knoten, IReadOnlyList<double[]> Punkte, string Art, string? Name);

/// <summary>Stand des gelieferten Gewässernetzes.</summary>
public enum NetzStand
{
    /// <summary>Eben aus einer Quelle geholt.</summary>
    Neu,

    /// <summary>Aus dem Zwischenspeicher.</summary>
    Zwischenspeicher,

    /// <summary>Keine Quelle hat geantwortet: abgelaufene Daten aus dem Zwischenspeicher.</summary>
    Veraltet,

    /// <summary>Keine Quelle hat geantwortet: Das Gerät fragt Overpass selbst (<see cref="GewaessernetzDto.Abfrage"/>) und meldet das Ergebnis.</summary>
    Ausstehend,
}

/// <summary>
/// Gewässernetz eines Ausschnitts (SG-10). Bei <see cref="NetzStand.Ausstehend"/> ist die Liste leer; das Gerät fragt dann die
/// <see cref="Server"/> mit der <see cref="Abfrage"/> direkt und liefert das Ergebnis mit «GewaessernetzMelden» für alle.
/// </summary>
public sealed record GewaessernetzDto(IReadOnlyList<GewaesserwegDto> Wege, NetzStand Stand, string? Quelle, string? Abfrage, IReadOnlyList<string> Server);

public sealed record GewaessernetzMeldenAnfrage(AusschnittAnfrage Ausschnitt, IReadOnlyList<GewaesserwegDto> Wege);

/// <summary>Ergebnis einer direkten Abfrage des Geräts bei einem Overpass-Server.</summary>
public sealed record GeraeteergebnisDto(string Adresse, bool Ok, double Ms, string? Fehler);

public sealed record GeraeteergebnisseAnfrage(IReadOnlyList<GeraeteergebnisDto> Ergebnisse);

/// <summary>Objekt am Gewässer (KA-16); Punkte als [Breite, Länge], null bei einem Punkt.</summary>
public sealed record ObjektDto(
    string Ref,
    string Art,
    string Name,
    string? Gewaesser,
    IReadOnlyDictionary<string, string> Merkmale,
    double Breite,
    double Laenge,
    IReadOnlyList<double[]>? Punkte,
    bool Linie);

/// <summary>Objekte einer Kachel von 0,1 Grad; <see cref="Veraltet"/>, wenn keine Quelle geantwortet hat und ältere Daten kommen.</summary>
public sealed record ObjektkachelDto(int X, int Y, IReadOnlyList<ObjektDto> Objekte, string Quelle, DateTimeOffset Zeit, bool Veraltet);

public sealed record ObjektartDto(string Schluessel, string Bezeichnung, string Kuerzel, string Symbol);

/// <summary>Eine Datenbankquelle, wie sie die Konfiguration einrichtet (Verbindungen und Schlüssel nie im Klartext).</summary>
public sealed record DatenbankquelleDto(bool Eingerichtet, bool An, string? Ziel, string Wege, string Objekte, bool MitSchluessel);

public sealed record OverpassQuelleDto(bool An, IReadOnlyList<string> Server, IReadOnlyList<string> Aus, IReadOnlyList<string> Standard);

/// <summary>Geodaten-Quellen der Plattform (KA-15). Reihenfolge mit den Schlüsseln postgis, pgapi, overpass.</summary>
public sealed record GeodatenQuellenDto(IReadOnlyList<string> Reihenfolge, DatenbankquelleDto PostGis, DatenbankquelleDto PostGisApi, OverpassQuelleDto Overpass, int CacheMinuten);

public sealed record GeodatenQuellenAnfrage(
    IReadOnlyList<string> Reihenfolge, bool PostGisAn, bool PostGisApiAn, bool OverpassAn, IReadOnlyList<string> OverpassServer, IReadOnlyList<string> OverpassAus, int CacheMinuten);

public sealed record StatistikZeileDto(
    string Adresse, string Herkunft, int Nutzungen, int Erfolge, int Fehler, int? MittelMs, DateTimeOffset? LetzterErfolg, DateTimeOffset? LetzterFehler, string? Fehlertext);

public sealed record QuellenstatistikDto(DateTimeOffset? Seit, IReadOnlyList<StatistikZeileDto> Zeilen);

/// <summary>Ergebnis eines Tests einer Datenbankquelle mit einer Beispielabfrage von 5 km um den Punkt (Standard Bern).</summary>
public sealed record QuellentestDto(bool Ok, string? Fehler, string? Hinweis, string? Version, int? Srid, long? Zeilen, int Wege, IReadOnlyList<string> Namen, int Ms, int? AbfrageMs);

public sealed record QuellentestAnfrage(double? Breite, double? Laenge);

/// <summary>Geodaten für andere Module, z. B. Abgleich übernommener fester Standorte (MB-17).</summary>
public interface IGeodaten
{
    Task<Result<ObjektkachelDto>> KachelAsync(int x, int y, CancellationToken ct);

    /// <summary>Kachel (x, y) eines Punkts.</summary>
    (int X, int Y) KachelVon(double breite, double laenge);

    /// <summary>Objektarten der Geodaten (KA-16).</summary>
    IReadOnlyList<ObjektartDto> Arten { get; }

    /// <summary>Gewässernetz eines Ausschnitts ohne angemeldete Person (öffentliche Ansicht, OE-02); ohne Rückfall im Gerät.</summary>
    Task<Result<GewaessernetzDto>> GewaessernetzAsync(AusschnittAnfrage ausschnitt, CancellationToken ct);
}
