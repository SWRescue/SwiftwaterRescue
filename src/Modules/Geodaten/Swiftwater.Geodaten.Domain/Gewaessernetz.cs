using System.Globalization;

namespace Swiftwater.Geodaten.Domain;

/// <summary>Ein Wasserlauf des Gewässernetzes wie bei Overpass: Knoten-IDs und Punkte gleich lang, Art river, stream oder canal.</summary>
public sealed record Gewaesserweg(long Id, IReadOnlyList<long> Knoten, IReadOnlyList<Punkt> Punkte, string Art, string? Name);

/// <summary>Eine Linie aus PostGIS oder der PostGIS-API, bevor sie zum Weg wird.</summary>
public sealed record Gewaesserlinie(long? Id, string Art, string? Name, IReadOnlyList<IReadOnlyList<Punkt>> Teile);

public static class Gewaessernetz
{
    /// <summary>Arten von Wasserläufen im Gewässernetz.</summary>
    public static readonly IReadOnlySet<string> Arten = new HashSet<string>(["river", "stream", "canal"], StringComparer.Ordinal);

    public const int MaxWege = 50_000;

    public const int NameMax = 200;

    /// <summary>
    /// Linien in Wege wie bei Overpass: gleiche Koordinaten (sieben Nachkommastellen) erhalten dieselbe Knoten-ID, damit die Geräte
    /// das Netz an Verzweigungen verbinden. Ohne ganzzahlige ID und für weitere Teile einer Mehrfachlinie negative IDs.
    /// </summary>
    public static IReadOnlyList<Gewaesserweg> AusLinien(IEnumerable<Gewaesserlinie> linien)
    {
        ArgumentNullException.ThrowIfNull(linien);
        var knotenIds = new Dictionary<string, long>(StringComparer.Ordinal);
        var wege = new List<Gewaesserweg>();
        long negativ = 0;
        foreach (var linie in linien)
        {
            if (!Arten.Contains(linie.Art))
            {
                continue;
            }

            var name = string.IsNullOrEmpty(linie.Name) ? null : Kuerzen(linie.Name, NameMax);
            for (var i = 0; i < linie.Teile.Count; i++)
            {
                var teil = linie.Teile[i];
                if (teil.Count < 2 || teil.Any(p => !p.Gueltig))
                {
                    continue;
                }

                var knoten = new long[teil.Count];
                for (var k = 0; k < teil.Count; k++)
                {
                    var schluessel = string.Create(CultureInfo.InvariantCulture, $"{teil[k].Breite:F7},{teil[k].Laenge:F7}");
                    if (!knotenIds.TryGetValue(schluessel, out var id))
                    {
                        id = knotenIds.Count + 1;
                        knotenIds[schluessel] = id;
                    }

                    knoten[k] = id;
                }

                var wegId = i == 0 && linie.Id is > 0 ? linie.Id.Value : --negativ;
                wege.Add(new Gewaesserweg(wegId, knoten, teil, linie.Art, name));
            }
        }

        return wege;
    }

    public static string Kuerzen(string text, int laenge)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length <= laenge ? text : text[..laenge];
    }
}
