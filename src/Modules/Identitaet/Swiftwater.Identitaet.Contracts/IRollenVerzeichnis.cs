namespace Swiftwater.Identitaet.Contracts;

/// <summary>Benutzerrolle in Kurzform für andere Module.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="IstSystemadministrator">Die feste Rolle Systemadministrator (alle Rechte).</param>
public sealed record RolleKurz(Guid Id, string Name, bool IstSystemadministrator);

/// <summary>Benutzerrollen des laufenden Mandanten für andere Module, z. B. wer welchen Einsatztyp starten darf.</summary>
public interface IRollenVerzeichnis
{
    Task<IReadOnlyList<RolleKurz>> ImMandantAsync(CancellationToken ct);

    /// <summary>Rollen, die das Konto im aktuellen Mandanten hat.</summary>
    Task<IReadOnlyList<Guid>> RollenVonAsync(Guid kontoId, CancellationToken ct);
}
