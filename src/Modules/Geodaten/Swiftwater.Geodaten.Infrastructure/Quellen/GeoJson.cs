using System.Text.Json;
using Swiftwater.Geodaten.Domain;

namespace Swiftwater.Geodaten.Infrastructure.Quellen;

/// <summary>Liest GeoJSON-Geometrien ([Länge, Breite]) in Punkte.</summary>
internal static class GeoJson
{
    public static Rohgeometrie? Geometrie(JsonElement g)
    {
        if (g.ValueKind != JsonValueKind.Object || !g.TryGetProperty("type", out var t) || !g.TryGetProperty("coordinates", out var c))
        {
            return null;
        }

        var typ = t.GetString() ?? "";
        return typ switch
        {
            "Point" => Punkt(c) is { } p ? new Rohgeometrie(typ, [[p]]) : null,
            "LineString" => new Rohgeometrie(typ, [Linie(c)]),
            "MultiLineString" => new Rohgeometrie(typ, [.. Liste(c).Select(Linie)]),
            "Polygon" => new Rohgeometrie(typ, Liste(c).Take(1).Select(Linie).ToList()),
            "MultiPolygon" => new Rohgeometrie(typ, [.. Liste(c).Select(p => Liste(p).Take(1).Select(Linie).FirstOrDefault() ?? [])]),
            _ => null,
        };
    }

    public static IReadOnlyDictionary<string, string> Merkmale(JsonElement e)
    {
        var r = new Dictionary<string, string>(StringComparer.Ordinal);
        if (e.ValueKind == JsonValueKind.String && e.GetString() is { } text)
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                return Merkmale(doc.RootElement.Clone());
            }
            catch (JsonException)
            {
                return r;
            }
        }

        if (e.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in e.EnumerateObject())
            {
                if (p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                {
                    r[p.Name] = p.Value.ToString();
                }
            }
        }

        return r;
    }

    public static string? Text(JsonElement o, string name) =>
        o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.String or JsonValueKind.Number ? v.ToString() : null;

    public static long? Zahl(JsonElement o, string name) =>
        o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var z) ? z
        : o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var s) && s.ValueKind == JsonValueKind.String && long.TryParse(s.GetString(), out var y) ? y : null;

    private static IEnumerable<JsonElement> Liste(JsonElement e) => e.ValueKind == JsonValueKind.Array ? [.. e.EnumerateArray()] : [];

    private static List<Punkt> Linie(JsonElement e) => [.. Liste(e).Select(Punkt).Where(p => p is not null).Select(p => p!.Value)];

    private static Punkt? Punkt(JsonElement e) =>
        e.ValueKind == JsonValueKind.Array && e.GetArrayLength() >= 2 && e[0].TryGetDouble(out var lo) && e[1].TryGetDouble(out var la)
            ? new Punkt(la, lo)
            : null;
}
