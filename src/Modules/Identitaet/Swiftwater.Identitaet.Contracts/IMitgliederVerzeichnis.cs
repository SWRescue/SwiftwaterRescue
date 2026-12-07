namespace Swiftwater.Identitaet.Contracts;

/// <summary>Status einer Person in einer Organisation.</summary>
public enum MitgliedStatus
{
    Eingeladen = 1,
    Aktiv = 2,

    /// <summary>Deaktiviert (BE-06): abgemeldet, Daten bleiben, reaktivierbar.</summary>
    Deaktiviert = 3,
}

/// <summary>Kurzangaben einer Person für andere Module.</summary>
/// <param name="KontoId">Kennung des Kontos.</param>
/// <param name="Name">Angezeigter Name.</param>
/// <param name="Anmeldename">Anmeldename.</param>
/// <param name="Status">Status in der Organisation.</param>
public sealed record MitgliedKurz(Guid KontoId, string Name, string Anmeldename, MitgliedStatus Status);

/// <summary>Personen der Organisation des laufenden Mandanten, für andere Module (Namen, Status, Organisationen).</summary>
public interface IMitgliederVerzeichnis
{
    /// <summary>Alle Personen des aktuellen Mandanten mit Status, auch eingeladene und deaktivierte.</summary>
    Task<IReadOnlyList<MitgliedKurz>> ImMandantAsync(CancellationToken ct);

    /// <summary>Organisationen (Mandanten), in denen das Konto aktives Mitglied ist.</summary>
    Task<IReadOnlyList<Guid>> MandantenAsync(Guid kontoId, CancellationToken ct);
}
