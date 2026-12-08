using System.Collections.Frozen;
using System.Text.Json;
using System.Text.RegularExpressions;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Infrastructure.Dokumente;

/// <summary>
/// Texte der Oberfläche für Dokumente, die der Server erzeugt. Quelle sind die Wörterbücher des Webs
/// (<c>web/public/i18n/*.json</c>, als Ressource eingebettet), damit Oberfläche und Dokumente gleich lauten.
/// Fehlt ein Schlüssel in der Sprache, gilt Deutsch, sonst der Schlüssel selbst.
/// </summary>
internal sealed partial class Texte : ITexte
{
    private const string Vorgabe = "de";

    private static readonly Lazy<FrozenDictionary<string, FrozenDictionary<string, string>>> Woerterbuecher = new(Laden);

    public string Text(string sprache, string schluessel, IReadOnlyDictionary<string, string>? werte = null)
    {
        var alle = Woerterbuecher.Value;
        var text = (alle.TryGetValue(sprache, out var w) && w.TryGetValue(schluessel, out var t)) ? t
            : alle.TryGetValue(Vorgabe, out var d) && d.TryGetValue(schluessel, out var td) ? td
            : schluessel;
        return werte is null || werte.Count == 0
            ? text
            : Platzhalter().Replace(text, m => werte.TryGetValue(m.Groups[1].Value, out var v) ? v : string.Empty);
    }

    [GeneratedRegex(@"\{\{\s*(\w+)\s*\}\}")]
    private static partial Regex Platzhalter();

    private static FrozenDictionary<string, FrozenDictionary<string, string>> Laden()
    {
        var assembly = typeof(Texte).Assembly;
        var ergebnis = new Dictionary<string, FrozenDictionary<string, string>>();
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("I18n.", StringComparison.Ordinal)))
        {
            using var s = assembly.GetManifestResourceStream(name)!;
            using var doc = JsonDocument.Parse(s);
            var flach = new Dictionary<string, string>();
            Flachlegen(doc.RootElement, string.Empty, flach);
            ergebnis[name["I18n.".Length..^".json".Length]] = flach.ToFrozenDictionary();
        }

        return ergebnis.ToFrozenDictionary();
    }

    private static void Flachlegen(JsonElement e, string praefix, Dictionary<string, string> ziel)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in e.EnumerateObject())
            {
                Flachlegen(p.Value, praefix.Length == 0 ? p.Name : praefix + "." + p.Name, ziel);
            }
        }
        else if (e.ValueKind == JsonValueKind.String)
        {
            ziel[praefix] = e.GetString()!;
        }
    }
}
