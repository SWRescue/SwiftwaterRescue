namespace Swiftwater.Identitaet.Contracts;

/// <summary>Was ein Konto im Mandanten der laufenden Anfrage darf.</summary>
/// <param name="IstMitglied">Aktive Mitgliedschaft im Mandanten.</param>
/// <param name="ZweiFaktorFehlt">Die Organisation verlangt die Zwei-Faktor-Anmeldung, das Konto hat sie nicht eingerichtet.</param>
/// <param name="IstSystemadministrator">Hat die Rolle Systemadministrator (alle Rechte, BE-03).</param>
/// <param name="Rechte">Wirksame Rechte aus allen Rollen.</param>
public sealed record Berechtigung(bool IstMitglied, bool ZweiFaktorFehlt, bool IstSystemadministrator, IReadOnlySet<string> Rechte)
{
    public static Berechtigung Keine { get; } = new(false, false, false, new HashSet<string>());

    public bool Hat(string recht) => IstMitglied && Rechte.Contains(recht);
}

/// <summary>
/// Liest die Berechtigung eines Kontos im aktuellen Mandanten, je Anfrage aus der Datenbank (Änderungen an
/// Rollen gelten sofort, ADR 0005); innerhalb einer Anfrage zwischengespeichert. Für Policies und andere Module.
/// </summary>
public interface IBerechtigungen
{
    Task<Berechtigung> ImMandantAsync(Guid kontoId, CancellationToken ct);
}
