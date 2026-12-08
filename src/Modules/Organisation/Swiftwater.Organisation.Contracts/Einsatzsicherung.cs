using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Contracts;

/// <summary>Sicherung eines Einsatzes vor dem Anonymisieren (LO-23).</summary>
public interface IEinsatzsicherung
{
    /// <summary>Ob der Einsatz schon gesichert ist.</summary>
    Task<bool> VorhandenAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Sichert alle Daten des Einsatzes aus allen Modulen; ein Fehler verhindert die Anonymisierung.</summary>
    Task<Result> SichernAsync(Guid einsatzId, CancellationToken ct);
}
