namespace Swiftwater.Organisation.Contracts;

/// <summary>Einsatzgruppen des laufenden Mandanten für andere Module (Einsatztypen, Aufgebot).</summary>
public interface IGruppenVerzeichnis
{
    Task<IReadOnlyList<GruppeDto>> GruppenAsync(CancellationToken ct);
}
