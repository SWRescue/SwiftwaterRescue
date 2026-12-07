using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Domain.Mandanten;

/// <summary>
/// Kennung eines Mandanten in Adressen: Pfad <c>/api/t/{kennung}</c> und optional Subdomain
/// (Entscheid 13). Darum nur Kleinbuchstaben, Ziffern und Bindestrich, wie bei DNS-Namen.
/// </summary>
public sealed partial record MandantKennung
{
    public const int MaxLaenge = 40;

    // Wörter, die als Subdomain oder Pfad der Plattform selbst gebraucht werden
    private static readonly HashSet<string> Reserviert =
        ["api", "www", "admin", "app", "static", "assets", "t", "plattform", "login", "anmeldung"];

    private MandantKennung(string wert) => Wert = wert;

    public string Wert { get; }

    public static Result<MandantKennung> Lesen(string? eingabe)
    {
        var wert = eingabe?.Trim().ToLowerInvariant() ?? string.Empty;

        if (!Muster().IsMatch(wert))
        {
            return Fehler.Validierung(
                "mandant.kennung_ungueltig",
                $"Die Kennung muss 2 bis {MaxLaenge} Zeichen lang sein und darf nur a–z, 0–9 und Bindestrich enthalten (nicht am Anfang oder Ende).");
        }

        return Reserviert.Contains(wert)
            ? Fehler.Validierung("mandant.kennung_reserviert", $"Die Kennung «{wert}» ist für die Plattform reserviert.")
            : new MandantKennung(wert);
    }

    /// <summary>Für das Laden aus der Datenbank; dort stehen nur geprüfte Werte.</summary>
    public static MandantKennung AusDatenbank(string wert) => new(wert);

    public override string ToString() => Wert;

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,38}[a-z0-9])$")]
    private static partial Regex Muster();
}
