namespace Swiftwater.Identitaet.Contracts;

/// <summary>Angemeldetes Konto einer Anfrage, nach Prüfung der Sitzung.</summary>
/// <param name="KontoId">Kennung des Kontos.</param>
/// <param name="SitzungId">Kennung der Sitzung (Gerät).</param>
/// <param name="PasswortWechselNoetig">Nur Konto-Endpunkte erlaubt, bis ein neues Passwort gesetzt ist.</param>
/// <param name="IstPlattformAdministrator">Darf Organisationen verwalten.</param>
public sealed record AngemeldetesKonto(Guid KontoId, Guid SitzungId, bool PasswortWechselNoetig, bool IstPlattformAdministrator);

/// <summary>
/// Prüft je Anfrage, ob die Sitzung des Zugriffstokens noch gilt: Abmelden (KO-07) und Zurücksetzen des
/// Passworts (KO-03) wirken damit sofort, nicht erst nach Ablauf des Zugriffstokens.
/// </summary>
public interface ISitzungspruefung
{
    Task<AngemeldetesKonto?> PruefenAsync(Guid kontoId, Guid sitzungId, CancellationToken ct);
}
