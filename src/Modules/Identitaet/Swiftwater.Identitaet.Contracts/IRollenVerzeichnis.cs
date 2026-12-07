namespace Swiftwater.Identitaet.Contracts;

/// <summary>Benutzerrolle in Kurzform für andere Module.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="IstSystemadministrator">Die feste Rolle Systemadministrator (alle Rechte).</param>
public sealed record RolleKurz(Guid Id, string Name, bool IstSystemadministrator);

/// <summary>Welche Einsatzgruppen eine Person aufbieten darf (EI-15): alle oder die genannten.</summary>
/// <param name="Alle">Alle Einsatzgruppen und «Alle aufbietbaren Personen».</param>
/// <param name="Gruppen">Einzelne Einsatzgruppen.</param>
public sealed record Aufgebotsrecht(bool Alle, IReadOnlyList<Guid> Gruppen);

/// <summary>Benutzerrollen des laufenden Mandanten für andere Module, z. B. wer welchen Einsatztyp starten darf.</summary>
public interface IRollenVerzeichnis
{
    Task<IReadOnlyList<RolleKurz>> ImMandantAsync(CancellationToken ct);

    /// <summary>Rollen, die das Konto im aktuellen Mandanten hat.</summary>
    Task<IReadOnlyList<Guid>> RollenVonAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Aufgebotsrecht aus allen Rollen des Kontos im aktuellen Mandanten zusammen.</summary>
    Task<Aufgebotsrecht> AufgebotsrechtAsync(Guid kontoId, CancellationToken ct);
}
