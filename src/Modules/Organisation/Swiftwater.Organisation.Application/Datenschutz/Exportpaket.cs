using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Datenschutz;

/// <summary>Baut das ZIP eines Auszugs oder Exports: je Tabelle JSON und CSV, Dateien, Standorte als GeoJSON (RC-07, RC-08).</summary>
public static class Exportpaket
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static byte[] Zip(IReadOnlyList<Exporttabelle> tabellen, IReadOnlyList<Exportdatei> dateien, object uebersicht, bool standorte)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            Schreiben(zip, "uebersicht.json", JsonSerializer.SerializeToUtf8Bytes(uebersicht, Json));
            foreach (var t in tabellen)
            {
                var basis = $"{Dateiname(t.Modul)}/{Dateiname(t.Name)}";
                Schreiben(zip, basis + ".json", JsonSerializer.SerializeToUtf8Bytes(AlsObjekte(t), Json));
                Schreiben(zip, basis + ".csv", Csv(t));
            }

            if (standorte)
            {
                Schreiben(zip, "standorte.geojson", JsonSerializer.SerializeToUtf8Bytes(GeoJson(tabellen), Json));
            }

            foreach (var d in dateien.DistinctBy(d => d.Pfad))
            {
                Schreiben(zip, d.Pfad, d.Inhalt);
            }
        }

        return ms.ToArray();
    }

    private static void Schreiben(ZipArchive zip, string pfad, byte[] inhalt)
    {
        var eintrag = zip.CreateEntry(pfad, CompressionLevel.Optimal);
        using var s = eintrag.Open();
        s.Write(inhalt);
    }

    /// <summary>Nur Buchstaben, Ziffern, Bindestrich und Unterstrich.</summary>
    public static string Dateiname(string s) =>
        new(s.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());

    public static List<Dictionary<string, object?>> AlsObjekte(Exporttabelle t) =>
        t.Zeilen.Select(z => t.Spalten.Select((s, i) => (s, z[i])).ToDictionary(x => x.s, x => x.Item2)).ToList();

    /// <summary>CSV mit Strichpunkt und UTF-8-BOM, damit Excel Umlaute und Spalten erkennt.</summary>
    public static byte[] Csv(Exporttabelle t)
    {
        var sb = new StringBuilder();
        sb.AppendJoin(';', t.Spalten.Select(Feld)).Append("\r\n");
        foreach (var z in t.Zeilen)
        {
            sb.AppendJoin(';', z.Select(w => Feld(Text(w)))).Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    public static string Text(object? w) => w switch
    {
        null => string.Empty,
        DateTimeOffset d => d.ToString("O", CultureInfo.InvariantCulture),
        DateTime d => d.ToString("O", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => w.ToString() ?? string.Empty,
    };

    private static string Feld(string s) =>
        s.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? "\"" + s.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : s;

    /// <summary>Alle Zeilen mit den Spalten <c>Breite</c> und <c>Laenge</c> als Punkte (Standortverlauf).</summary>
    public static JsonObject GeoJson(IReadOnlyList<Exporttabelle> tabellen)
    {
        var features = new JsonArray();
        foreach (var t in tabellen)
        {
            var b = IndexVon(t, "Breite");
            var l = IndexVon(t, "Laenge");
            if (b < 0 || l < 0)
            {
                continue;
            }

            foreach (var z in t.Zeilen)
            {
                if (Zahl(z[b]) is not { } breite || Zahl(z[l]) is not { } laenge)
                {
                    continue;
                }

                var eigenschaften = new JsonObject { ["modul"] = t.Modul, ["tabelle"] = t.Name };
                for (var i = 0; i < t.Spalten.Count; i++)
                {
                    if (i != b && i != l && z[i] is not null)
                    {
                        eigenschaften[t.Spalten[i]] = z[i] is int or long or double or bool ? JsonValue.Create(z[i]) : Text(z[i]);
                    }
                }

                features.Add(new JsonObject
                {
                    ["type"] = "Feature",
                    ["geometry"] = new JsonObject { ["type"] = "Point", ["coordinates"] = new JsonArray(laenge, breite) },
                    ["properties"] = eigenschaften,
                });
            }
        }

        return new JsonObject { ["type"] = "FeatureCollection", ["features"] = features };
    }

    private static int IndexVon(Exporttabelle t, string spalte) => t.Spalten.ToList().IndexOf(spalte);

    private static double? Zahl(object? w) => w switch
    {
        double d => d,
        float f => f,
        decimal m => (double)m,
        _ => null,
    };
}
