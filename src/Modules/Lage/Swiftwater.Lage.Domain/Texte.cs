using System.Text.RegularExpressions;

namespace Swiftwater.Lage.Domain;

/// <summary>Hilfen für Texte und Farben der Lagedaten.</summary>
public static partial class Texte
{
    /// <summary>Getrimmt, Leerräume zusammengefasst, auf <paramref name="max"/> Zeichen gekürzt; leer = null.</summary>
    public static string? Kurz(string? wert, int max)
    {
        var t = Leerraum().Replace(wert ?? string.Empty, " ").Trim();
        return t.Length == 0 ? null : t.Length > max ? t[..max] : t;
    }

    public static string? Farbe(string? wert) =>
        wert is not null && FarbeMuster().IsMatch(wert.Trim()) ? wert.Trim().ToLowerInvariant() : null;

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex FarbeMuster();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Leerraum();
}
