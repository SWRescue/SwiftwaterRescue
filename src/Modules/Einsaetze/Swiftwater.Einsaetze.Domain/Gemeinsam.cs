using System.Text.RegularExpressions;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>Hilfen für Texte, Farben und Koordinaten der Einsatzdaten.</summary>
public static partial class Pruefen
{
    /// <summary>Getrimmter Text, null bei leer oder zu lang.</summary>
    public static string? Pflicht(string? wert, int max)
    {
        var t = wert?.Trim() ?? string.Empty;
        return t.Length is 0 || t.Length > max ? null : t;
    }

    /// <summary>Getrimmter Text oder null bei leer; zu lang ergibt <c>false</c>.</summary>
    public static bool Optional(string? wert, int max, out string? ergebnis)
    {
        var t = wert?.Trim();
        ergebnis = string.IsNullOrEmpty(t) ? null : t;
        return ergebnis is null || ergebnis.Length <= max;
    }

    /// <summary>Breite und Länge beide leer oder beide gültig (WGS84).</summary>
    public static bool Koordinaten(double? breite, double? laenge) =>
        (breite is null && laenge is null)
        || (breite is >= -90 and <= 90 && laenge is >= -180 and <= 180 && double.IsFinite(breite.Value) && double.IsFinite(laenge.Value));

    public static string? Farbe(string? wert) =>
        wert is not null && FarbeMuster().IsMatch(wert.Trim()) ? wert.Trim().ToLowerInvariant() : null;

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex FarbeMuster();
}
