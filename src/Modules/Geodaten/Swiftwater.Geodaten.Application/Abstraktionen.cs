using Swiftwater.Geodaten.Contracts;
using Swiftwater.Geodaten.Domain;

namespace Swiftwater.Geodaten.Application;

/// <summary>Zwischenspeicher, Statistik und Einstellungen (gemeinsame Datenbank, Schema «geodaten»).</summary>
public interface IGeodatenSpeicher
{
    /// <summary>Einstellungen; fehlen sie, die Standardwerte (beim Speichern angelegt).</summary>
    Task<Geodateneinstellungen> EinstellungenAsync(CancellationToken ct);

    Task<Netzeintrag?> NetzAsync(string schluessel, CancellationToken ct);

    void Hinzufuegen(Netzeintrag eintrag);

    Task<Objektkachel?> KachelAsync(int x, int y, CancellationToken ct);

    void Hinzufuegen(Objektkachel kachel);

    Task<IReadOnlyList<Quellenstatistik>> StatistikenAsync(CancellationToken ct);

    /// <summary>Zählt eine Abfrage sofort und unabhängig vom Rest; Fehler dabei stören die Abfrage nie.</summary>
    Task ZaehlenAsync(string adresse, Herkunft herkunft, bool ok, double ms, string? fehler, CancellationToken ct);

    Task StatistikLoeschenAsync(CancellationToken ct);

    /// <summary>Entfernt Netze und Kacheln, die auch als Rückfall zu alt sind.</summary>
    Task AufraeumenAsync(DateTimeOffset netzeVor, DateTimeOffset kachelnVor, CancellationToken ct);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Quelle wirft diese Ausnahme mit einer kurzen, zeigbaren Meldung (ohne Verbindungsdaten).</summary>
public sealed class QuellenException(string meldung, Exception? innere = null) : Exception(meldung, innere);

/// <summary>Eingerichtete Datenbankquelle aus der Konfiguration: PostGIS direkt oder PostGIS-API.</summary>
public interface IDatenbankquelle
{
    Quelle Art { get; }

    DatenbankquelleDto Beschreibung(bool an);

    bool Eingerichtet { get; }

    Task<IReadOnlyList<Gewaesserlinie>> LinienAsync(Ausschnitt ausschnitt, CancellationToken ct);

    Task<IReadOnlyList<ObjektAmGewaesser>> ObjekteAsync((double Sued, double West, double Nord, double Ost) rechteck, CancellationToken ct);

    Task<QuellentestDto> TestenAsync(Punkt punkt, CancellationToken ct);
}

public interface IOverpass
{
    /// <summary>Fragt einen Server; wirft <see cref="QuellenException"/> ohne gültige Antwort.</summary>
    Task<IReadOnlyList<OsmElement>> AbfragenAsync(string server, string abfrage, CancellationToken ct);
}

/// <summary>Offene Abfragen, für die der Server das Gewässernetz vom Gerät annimmt (nur im Speicher, eine Instanz).</summary>
public interface IGeraeteanfragen
{
    void Merken(Guid kontoId, string schluessel);

    /// <summary>Gibt es eine offene Abfrage dieses Kontos für den Schlüssel (höchstens zehn Minuten alt)? Löst sie ein.</summary>
    bool Einloesen(Guid kontoId, string schluessel);
}
