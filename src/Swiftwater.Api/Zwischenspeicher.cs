using System.Text.RegularExpressions;

namespace Swiftwater.Api;

/// <summary>Regeln für den Zwischenspeicher der ausgelieferten Oberfläche (RB-08).</summary>
public static partial class Zwischenspeicher
{
    /// <summary>Cache-Control für eine statische Datei: lange für Dateien mit Hash im Namen, sonst immer nachfragen.</summary>
    public static string Fuer(string dateiname) =>
        MitHash().IsMatch(dateiname) ? "public, max-age=31536000, immutable" : "no-cache";

    // Angular hängt beim Build einen Hash aus acht Zeichen an (main-ABCD1234.js, chunk-…, styles-….css).
    [GeneratedRegex(@"-[A-Z0-9]{8}\.(js|css|woff2?|ttf)$")]
    private static partial Regex MitHash();
}
