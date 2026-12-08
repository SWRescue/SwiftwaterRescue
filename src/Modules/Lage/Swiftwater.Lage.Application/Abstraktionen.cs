using Swiftwater.Lage.Domain;

namespace Swiftwater.Lage.Application;

/// <summary>Lagedaten des Mandanten (Datenbank des Mandanten, Schema «lage»).</summary>
public interface ILageSpeicher
{
    Task<Einsatzlage?> LageAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Nicht entfernte Markierungen des Einsatzes.</summary>
    Task<IReadOnlyList<Markierung>> MarkierungenAsync(Guid einsatzId, CancellationToken ct);

    Task<Markierung?> MarkierungAsync(Guid einsatzId, Guid id, CancellationToken ct);

    /// <summary>Alle Markierungen des Einsatzes, auch entfernte (Replay, AR-04).</summary>
    Task<IReadOnlyList<Markierung>> AlleMarkierungenAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Anzahl Zeilen und letzte Zeit der abgesuchten Strecken (Stand für die Geräte).</summary>
    Task<(int Anzahl, DateTimeOffset? Letzte)> AbsuchestandAsync(Guid einsatzId, CancellationToken ct);

    Task<IReadOnlyList<Absuche>> AbsucheAsync(Guid einsatzId, DateTimeOffset seit, CancellationToken ct);

    /// <summary>Vorhandene Zeilen der Art zu den Schlüsseln.</summary>
    Task<IReadOnlyList<Absuche>> AbsucheAsync(Guid einsatzId, Absucheart art, IReadOnlyCollection<string> schluessel, CancellationToken ct);

    /// <summary>Einstellungen des Mandanten; ohne gespeicherte die Standardwerte (zum Speichern hinzugefügt).</summary>
    Task<Lageeinstellungen> EinstellungenAsync(CancellationToken ct);

    Task<IReadOnlyList<Standortkategorie>> KategorienAsync(CancellationToken ct);

    Task<IReadOnlyList<Standorteigenschaft>> EigenschaftenAsync(CancellationToken ct);

    Task<IReadOnlyList<FesterStandort>> StandorteAsync(CancellationToken ct);

    Task<FesterStandort?> StandortAsync(Guid id, CancellationToken ct);

    /// <summary>Mit den Geodaten verknüpfte Standorte, die am längsten nicht geprüft wurden.</summary>
    Task<IReadOnlyList<FesterStandort>> ZumAbgleichAsync(int max, DateTimeOffset geprueftVor, CancellationToken ct);

    void Hinzufuegen(Einsatzlage lage);

    void Hinzufuegen(Markierung markierung);

    void Hinzufuegen(Absuche absuche);

    void Hinzufuegen(Standortkategorie kategorie);

    void Hinzufuegen(Standorteigenschaft eigenschaft);

    void Hinzufuegen(FesterStandort standort);

    void Entfernen(Standortkategorie kategorie);

    void Entfernen(Standorteigenschaft eigenschaft);

    void Entfernen(FesterStandort standort);

    /// <summary>Konto gelöscht: Personenbezug in Markierungen und abgesuchten Strecken entfernen.</summary>
    Task AnonymisierenAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Speichert; ein Konflikt mit einem eindeutigen Schlüssel (gleichzeitige Meldung) gibt false.</summary>
    Task<bool> SpeichernAsync(CancellationToken ct);
}

/// <summary>Eigene Vektorkarte (KA-14): Adresse der PMTiles-Datei aus der Konfiguration, null = nicht eingerichtet.</summary>
public interface IEigeneKarte
{
    string? Url { get; }
}
