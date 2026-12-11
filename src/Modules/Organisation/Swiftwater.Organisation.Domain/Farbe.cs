using System.Text.RegularExpressions;

namespace Swiftwater.Organisation.Domain;

/// <summary>Farben als <c>#rrggbb</c> (KO-11): andere Werte nimmt der Server nicht an.</summary>
public static partial class Farbe
{
    /// <summary>Gut unterscheidbare Farben für neue Einsatzgruppen, in dieser Reihenfolge vergeben (EI-13).</summary>
    public static IReadOnlyList<string> Palette { get; } =
    [
        "#1f77b4", "#d62728", "#2ca02c", "#ff7f0e", "#9467bd", "#8c564b", "#e377c2", "#17becf",
        "#bcbd22", "#7f7f7f", "#393b79", "#637939", "#8c6d31", "#843c39", "#7b4173", "#3182bd",
    ];

    public static bool IstGueltig(string? wert) => wert is not null && Muster().IsMatch(wert);

    /// <summary>Erste Farbe der Palette, die noch keine Gruppe hat; sonst reihum.</summary>
    public static string NaechsteFreie(IEnumerable<string> verwendet)
    {
        var belegt = verwendet.Select(f => f.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        return Palette.FirstOrDefault(f => !belegt.Contains(f)) ?? Palette[belegt.Count % Palette.Count];
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex Muster();
}
