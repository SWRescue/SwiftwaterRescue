using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Datenschutz;

/// <summary>Quellen des Einsatzarchivs (LO-22).</summary>
public static class Archivquellen
{
    /// <summary>Aktueller Stand der Datenbank.</summary>
    public const string Aktuell = "aktuell";

    /// <summary>Sicherung vor dem Anonymisieren (LO-23).</summary>
    public const string Sicherung = "sicherung";

    public static readonly IReadOnlyList<string> Alle = [Aktuell, Sicherung];
}

/// <summary>Auswahl vor dem Export.</summary>
public sealed record EinsatzarchivInfoAbfrage(Guid EinsatzId);

/// <summary>Einsatzarchiv als ZIP (LO-22).</summary>
/// <param name="Akteur">Wer exportiert (Protokoll).</param>
/// <param name="EinsatzId">Der Einsatz.</param>
/// <param name="Quelle"><see cref="Archivquellen"/>.</param>
/// <param name="Anonym">Bezeichnungen statt Namen, ohne Beschreibungen, Feedback-Antworten und Dateien.</param>
/// <param name="Sprache">Sprache der Dokumente, sonst Deutsch.</param>
public sealed record EinsatzarchivBefehl(Guid Akteur, Guid EinsatzId, string Quelle, bool Anonym, string? Sprache);

/// <summary>
/// Einsatzarchiv (LO-22): ein beendeter Einsatz als ZIP, lesbar ohne die App. Daten aller Module je Tabelle als JSON und
/// CSV, Dokumente aus dem Einsatzmodul (Log, Nachrichten, After Action Review), Standortverläufe als GeoJSON und GPX,
/// Beschreibung mit SHA-256-Prüfsummen. Quelle ist der aktuelle Stand oder die Sicherung vor dem Anonymisieren.
/// </summary>
public sealed partial class EinsatzarchivHandler(
    IOrganisationSpeicher speicher,
    IEnumerable<IDatenexport> module,
    IEinsatzarchivquelle quelle,
    IApplikationslog log,
    TimeProvider zeit)
    : IHandler<EinsatzarchivBefehl, Exportdownload>, IHandler<EinsatzarchivInfoAbfrage, EinsatzarchivInfoDto>
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private static readonly TimeZoneInfo Schweiz = Zone();

    /// <summary>Spalten, die im anonymen Archiv leer bleiben (Beschreibungen und Freitexte zu Personen).</summary>
    private static readonly HashSet<string> FreitextSpalten =
        new(["Beschreibung", "Bemerkung", "Notiz", "Mitteilung", "Email", "Telefon", "Anmeldename"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Spalten mit Zeitpunkten für die GPX-Spuren, in dieser Reihenfolge gesucht.</summary>
    private static readonly string[] Zeitspalten = ["Zeit", "Zeitpunkt", "Erfasst", "ErstelltAm", "Erstellt"];

    /// <summary>Spalten, nach denen Spuren getrennt werden (Person, Rettling, Fahrzeug, Luftfahrzeug).</summary>
    private static readonly string[] Spurspalten = ["KontoId", "RettlingId", "FahrzeugId", "Kennung", "Icao", "Hex"];

    public static readonly Fehler QuelleUngueltig = Fehler.Validierung("archiv.quelle_ungueltig", "Quelle muss «aktuell» oder «sicherung» sein.");
    public static readonly Fehler KeineSicherung = Fehler.NichtGefunden("archiv.keine_sicherung", "Zu diesem Einsatz gibt es keine Sicherung vor dem Anonymisieren.");

    public async Task<Result<EinsatzarchivInfoDto>> Handle(EinsatzarchivInfoAbfrage anfrage, CancellationToken ct)
    {
        var teile = await quelle.TeileAsync(anfrage.EinsatzId, false, "de", ct);
        if (!teile.IstErfolg)
        {
            return teile.Fehler;
        }

        var s = await speicher.EinsatzsicherungAsync(anfrage.EinsatzId, ct);
        return new EinsatzarchivInfoDto(teile.Wert.Anonymisiert, s?.Erstellt);
    }

    public async Task<Result<Exportdownload>> Handle(EinsatzarchivBefehl anfrage, CancellationToken ct)
    {
        if (!Archivquellen.Alle.Contains(anfrage.Quelle))
        {
            return QuelleUngueltig;
        }

        var sprache = anfrage.Sprache is "de" or "en" or "fr" or "it" ? anfrage.Sprache : "de";
        var vorab = await quelle.TeileAsync(anfrage.EinsatzId, anfrage.Anonym, sprache, ct);
        if (!vorab.IstErfolg)
        {
            return vorab.Fehler;
        }

        // Der aktuelle Stand eines anonymisierten Einsatzes ist immer anonym
        var anonym = anfrage.Anonym || (anfrage.Quelle == Archivquellen.Aktuell && vorab.Wert.Anonymisiert);
        var teile = anonym == anfrage.Anonym ? vorab.Wert : (await quelle.TeileAsync(anfrage.EinsatzId, true, sprache, ct)).Wert;

        List<Exporttabelle> tabellen;
        List<Exportdatei> dateien;
        if (anfrage.Quelle == Archivquellen.Sicherung)
        {
            if (await speicher.EinsatzsicherungAsync(anfrage.EinsatzId, ct) is not { } s)
            {
                return KeineSicherung;
            }

            (tabellen, dateien) = AusSicherung(s.Daten);
        }
        else
        {
            (tabellen, dateien) = await DatenschutzHandler.SammelnAsync(module, new Exportumfang(null, Dateien: !anonym, Einsatz: anfrage.EinsatzId), ct);
        }

        // Stammdaten zum Lesen der Verweise (Personen, Einrückoptionen, Einsatztyp, Funkkanäle, Fahrzeuge)
        var (alle, _) = await DatenschutzHandler.SammelnAsync(module, new Exportumfang(null, Dateien: false), ct);
        tabellen = MitVerweisen(tabellen, alle);

        if (anonym)
        {
            tabellen = Anonymisieren(tabellen, teile);
            dateien = [];
        }

        var jetzt = zeit.GetUtcNow();
        var zip = Bauen(tabellen, dateien, teile, anfrage.EinsatzId, anfrage.Quelle, anonym, jetzt);
        var datum = TimeZoneInfo.ConvertTime(teile.Alarmzeit, Schweiz).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await log.SchreibenAsync(Logstufe.Info, "archiv", $"Einsatzarchiv exportiert ({anfrage.Quelle}{(anonym ? ", anonym" : string.Empty)})", anfrage.Akteur, ct);
        return new Exportdownload(zip, "application/zip", $"Einsatzarchiv_{datum}_{Exportpaket.Dateiname(teile.Typ)}.zip");
    }

    /// <summary>Liest die Tabellen und Dateien aus dem ZIP der Sicherung.</summary>
    internal static (List<Exporttabelle> Tabellen, List<Exportdatei> Dateien) AusSicherung(byte[] daten)
    {
        var tabellen = new List<Exporttabelle>();
        var dateien = new List<Exportdatei>();
        using var zip = new ZipArchive(new MemoryStream(daten), ZipArchiveMode.Read);
        foreach (var e in zip.Entries)
        {
            var teile = e.FullName.Split('/');
            using var s = e.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            if (teile.Length == 2 && e.FullName.EndsWith(".json", StringComparison.Ordinal))
            {
                tabellen.Add(Tabelle(teile[0], teile[1][..^5], ms.ToArray()));
            }
            else if (teile.Length > 1 && !e.FullName.EndsWith(".csv", StringComparison.Ordinal))
            {
                dateien.Add(new Exportdatei(e.FullName, ms.ToArray()));
            }
        }

        return (tabellen.OrderBy(t => t.Modul, StringComparer.Ordinal).ThenBy(t => t.Name, StringComparer.Ordinal).ToList(), dateien);
    }

    private static Exporttabelle Tabelle(string modul, string name, byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        var zeilen = doc.RootElement.EnumerateArray().ToList();
        var spalten = zeilen.SelectMany(z => z.EnumerateObject().Select(p => p.Name)).Distinct().ToList();
        return new Exporttabelle(
            modul,
            name,
            spalten,
            zeilen.Select(z => (IReadOnlyList<object?>)spalten.Select(s => z.TryGetProperty(s, out var w) ? Wert(w) : null).ToList()).ToList());
    }

    private static object? Wert(JsonElement w) => w.ValueKind switch
    {
        JsonValueKind.String => w.GetString(),
        JsonValueKind.Number => w.TryGetInt64(out var l) ? l : (object)w.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => w.GetRawText(),
    };

    /// <summary>
    /// Ergänzt die Zeilen anderer Tabellen, auf die der Einsatz verweist (Kennung in Spalte «Id»), damit sich die
    /// Verweise ohne die App lesen lassen. Bereits enthaltene Zeilen bleiben unverändert.
    /// </summary>
    internal static List<Exporttabelle> MitVerweisen(IReadOnlyList<Exporttabelle> tabellen, IReadOnlyList<Exporttabelle> alle)
    {
        var verweise = tabellen.SelectMany(t => t.Zeilen.SelectMany(z => z)).Select(Kennung).OfType<Guid>().ToHashSet();
        var ergebnis = tabellen.ToDictionary(t => (t.Modul, t.Name));
        foreach (var t in alle)
        {
            var id = t.Spalten.ToList().IndexOf("Id");
            if (id < 0)
            {
                continue;
            }

            var vorhanden = ergebnis.TryGetValue((t.Modul, t.Name), out var bisher)
                ? bisher.Zeilen.Select(z => Kennung(z[id])).OfType<Guid>().ToHashSet()
                : [];
            var neu = t.Zeilen.Where(z => Kennung(z[id]) is { } g && verweise.Contains(g) && !vorhanden.Contains(g)).ToList();
            if (neu.Count == 0)
            {
                continue;
            }

            ergebnis[(t.Modul, t.Name)] = bisher is null ? t with { Zeilen = neu } : bisher with { Zeilen = [.. bisher.Zeilen, .. neu] };
        }

        return [.. ergebnis.Values.OrderBy(t => t.Modul, StringComparer.Ordinal).ThenBy(t => t.Name, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Anonymes Archiv: ohne Konten und Feedback-Antworten, Konto-Kennungen als Bezeichnung, Namen in Texten ersetzt,
    /// Beschreibungen leer.
    /// </summary>
    internal static List<Exporttabelle> Anonymisieren(IReadOnlyList<Exporttabelle> tabellen, Einsatzarchivteile teile)
    {
        var konten = tabellen.Where(t => t.Modul == "Identitaet" && t.Name == "Konten").SelectMany(t => t.Zeilen.Select(z => z[0]))
            .Select(Kennung).OfType<Guid>().ToHashSet();
        var weitere = new Dictionary<Guid, string>();
        string Person(Guid id)
        {
            if (teile.Personen.TryGetValue(id, out var p))
            {
                return p;
            }

            if (!weitere.TryGetValue(id, out var w))
            {
                w = $"Person {weitere.Count + 1}";
                weitere[id] = w;
            }

            return w;
        }

        string Text(string s)
        {
            foreach (var (name, ersatz) in teile.Namen)
            {
                if (name.Length >= 2)
                {
                    s = s.Replace(name, ersatz, StringComparison.CurrentCultureIgnoreCase);
                }
            }

            // Konto-Kennungen in Texten (z. B. Empfängerlisten als JSON)
            return GuidMuster().Replace(s, m => Guid.TryParse(m.Value, out var g) && (teile.Personen.ContainsKey(g) || konten.Contains(g)) ? Person(g) : m.Value);
        }

        return tabellen
            .Where(t => t.Modul != "Identitaet" && !t.Name.StartsWith("Feedbackantwort", StringComparison.Ordinal))
            .Select(t => t with
            {
                Zeilen = t.Zeilen.Select(z => (IReadOnlyList<object?>)z.Select((w, i) =>
                    FreitextSpalten.Contains(t.Spalten[i]) ? null
                    : Kennung(w) is { } g && (teile.Personen.ContainsKey(g) || konten.Contains(g)) ? Person(g)
                    : w is string s ? Text(s)
                    : w).ToList()).ToList(),
            })
            .ToList();
    }

    private static Guid? Kennung(object? w) => w switch
    {
        Guid g => g,
        string s when s.Length == 36 && Guid.TryParse(s, out var g) => g,
        _ => null,
    };

    internal static byte[] Bauen(
        IReadOnlyList<Exporttabelle> tabellen,
        IReadOnlyList<Exportdatei> dateien,
        Einsatzarchivteile teile,
        Guid einsatzId,
        string quelle,
        bool anonym,
        DateTimeOffset jetzt)
    {
        var inhalt = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var t in tabellen)
        {
            var basis = $"daten/{Exportpaket.Dateiname(t.Modul)}/{Exportpaket.Dateiname(t.Name)}";
            inhalt[basis + ".json"] = JsonSerializer.SerializeToUtf8Bytes(Exportpaket.AlsObjekte(t), Json);
            inhalt[basis + ".csv"] = Exportpaket.Csv(t);
        }

        foreach (var d in teile.Dokumente)
        {
            inhalt[d.Pfad] = d.Inhalt;
        }

        inhalt["standorte/standorte.geojson"] = JsonSerializer.SerializeToUtf8Bytes(Exportpaket.GeoJson(tabellen), Json);
        inhalt["standorte/standorte.gpx"] = Gpx(tabellen);
        foreach (var d in dateien)
        {
            inhalt.TryAdd(d.Pfad.StartsWith("dateien/", StringComparison.Ordinal) ? d.Pfad : "dateien/" + d.Pfad, d.Inhalt);
        }

        var summen = inhalt.Select(x => new { pfad = x.Key, bytes = x.Value.LongLength, sha256 = Convert.ToHexStringLower(SHA256.HashData(x.Value)) }).ToList();
        var beschreibung = new
        {
            art = "einsatzarchiv",
            einsatz = einsatzId,
            typ = teile.Typ,
            meldung = teile.Meldung,
            alarm = teile.Alarmzeit,
            beendet = teile.Beendet,
            stand = jetzt,
            quelle,
            anonym,
            version = Version(),
            hinweis = "Daten je Tabelle als JSON und CSV (Strichpunkt, UTF-8). Standorte als GeoJSON und GPX. Ohne Passwörter, Schlüssel und Zugangstoken."
                + (anonym ? " Anonym: Bezeichnungen statt Namen, ohne Beschreibungen, Feedback-Antworten und Dateien." : string.Empty),
            dateien = summen,
        };
        var pruefsummen = new StringBuilder();
        foreach (var s in summen)
        {
            pruefsummen.Append(s.sha256).Append("  ").Append(s.pfad).Append('\n');
        }

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            Schreiben(zip, "beschreibung.json", JsonSerializer.SerializeToUtf8Bytes(beschreibung, Json));
            Schreiben(zip, "pruefsummen.sha256", Encoding.UTF8.GetBytes(pruefsummen.ToString()));
            foreach (var (pfad, daten) in inhalt)
            {
                Schreiben(zip, pfad, daten);
            }
        }

        return ms.ToArray();
    }

    private static void Schreiben(ZipArchive zip, string pfad, byte[] inhalt)
    {
        using var s = zip.CreateEntry(pfad, CompressionLevel.Optimal).Open();
        s.Write(inhalt);
    }

    /// <summary>Spuren je Tabelle und Person, Rettling oder Fahrzeug, nach Zeit geordnet (GPX 1.1).</summary>
    internal static byte[] Gpx(IReadOnlyList<Exporttabelle> tabellen)
    {
        XNamespace ns = "http://www.topografix.com/GPX/1/1";
        var gpx = new XElement(ns + "gpx", new XAttribute("version", "1.1"), new XAttribute("creator", "Swiftwater Rescue"));
        foreach (var t in tabellen)
        {
            var spalten = t.Spalten.ToList();
            var b = spalten.IndexOf("Breite");
            var l = spalten.IndexOf("Laenge");
            var z = Zeitspalten.Select(x => spalten.IndexOf(x)).FirstOrDefault(i => i >= 0, -1);
            if (b < 0 || l < 0 || z < 0)
            {
                continue;
            }

            var g = Spurspalten.Select(x => spalten.IndexOf(x)).FirstOrDefault(i => i >= 0, -1);
            var punkte = t.Zeilen
                .Select(r => (Gruppe: g >= 0 ? Exportpaket.Text(r[g]) : string.Empty, Breite: Zahl(r[b]), Laenge: Zahl(r[l]), Zeit: Zeitpunkt(r[z])))
                .Where(p => p.Breite is not null && p.Laenge is not null)
                .GroupBy(p => p.Gruppe, StringComparer.Ordinal);
            foreach (var spur in punkte)
            {
                var segment = new XElement(ns + "trkseg");
                foreach (var p in spur.OrderBy(p => p.Zeit))
                {
                    var pt = new XElement(
                        ns + "trkpt",
                        new XAttribute("lat", p.Breite!.Value.ToString(CultureInfo.InvariantCulture)),
                        new XAttribute("lon", p.Laenge!.Value.ToString(CultureInfo.InvariantCulture)));
                    if (p.Zeit is { } zp)
                    {
                        pt.Add(new XElement(ns + "time", zp.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)));
                    }

                    segment.Add(pt);
                }

                var name = string.IsNullOrEmpty(spur.Key) ? $"{t.Modul}/{t.Name}" : $"{t.Modul}/{t.Name}: {spur.Key}";
                gpx.Add(new XElement(ns + "trk", new XElement(ns + "name", name), segment));
            }
        }

        using var ms = new MemoryStream();
        new XDocument(new XDeclaration("1.0", "utf-8", null), gpx).Save(ms);
        return ms.ToArray();
    }

    private static double? Zahl(object? w) => w switch
    {
        double d => d,
        float f => f,
        decimal m => (double)m,
        long n => n,
        int n => n,
        _ => null,
    };

    private static DateTimeOffset? Zeitpunkt(object? w) => w switch
    {
        DateTimeOffset d => d,
        DateTime d => new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Utc)),
        string s when DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) => d,
        _ => null,
    };

    private static TimeZoneInfo Zone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    private static string Version()
    {
        var a = Assembly.GetEntryAssembly() ?? typeof(EinsatzarchivHandler).Assembly;
        return a.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? a.GetName().Version?.ToString() ?? "0.0.0";
    }

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidMuster();
}
