namespace Swiftwater.Mittel.Contracts;

/// <summary>Ein Fahrzeug für andere Module (z. B. Fahrzeug-Checklisten, CL-02).</summary>
/// <param name="Id">Fahrzeug.</param>
/// <param name="Name">Name.</param>
/// <param name="ArtId">Fahrzeugart.</param>
/// <param name="Kuerzel">Kürzel oder leer.</param>
/// <param name="Reihenfolge">Position in der Verwaltung.</param>
public sealed record FahrzeugEintrag(Guid Id, string Name, Guid ArtId, string? Kuerzel, int Reihenfolge);

/// <summary>Fahrzeuge und Mängelliste des Mandanten für andere Module.</summary>
public interface IFahrzeugVerzeichnis
{
    /// <summary>Alle nicht gelöschten Fahrzeuge in der Reihenfolge der Verwaltung.</summary>
    Task<IReadOnlyList<FahrzeugEintrag>> FahrzeugeAsync(CancellationToken ct);

    /// <summary>Fahrzeug, in dem die Person im Einsatz sitzt (FZ-09), oder leer.</summary>
    Task<Guid?> FahrzeugImEinsatzAsync(Guid einsatzId, Guid kontoId, CancellationToken ct);

    /// <summary>Mangel in die Mängelliste des Fahrzeugs übernehmen (CL-08); leer, wenn das Fahrzeug fehlt.</summary>
    Task<Guid?> MangelMeldenAsync(Guid fahrzeugId, string text, bool einsatzrelevant, Guid von, CancellationToken ct);

    /// <summary>Übernommenen Mangel wieder entfernen (Mangel in der Checkliste zurückgezogen).</summary>
    Task MangelEntfernenAsync(Guid mangelId, CancellationToken ct);
}
