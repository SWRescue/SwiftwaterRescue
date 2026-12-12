using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Infrastructure.Quellen;

/// <summary>Abfragen an die GraphQL-Schnittstelle der Datenplattform des BAFU (Fehler kommen mit Status 200 und «errors»).</summary>
internal sealed class BafuDatenplattform(IHttpClientFactory http)
{
    public const string Adresse = "https://data.bafu.admin.ch/api";
    public const string HttpClientName = "umwelt.bafu";

    /// <summary>Liste unter <c>data.water.{bereich}.{liste}</c>; leer bei einem Fehler der Abfrage.</summary>
    public async Task<List<JsonElement>?> ListeAsync(string abfrage, string bereich, string liste, CancellationToken ct)
    {
        var client = http.CreateClient(HttpClientName);
        using var antwort = await client.PostAsJsonAsync(new Uri(Adresse), new { query = abfrage }, ct);
        if (!antwort.IsSuccessStatusCode)
        {
            return null;
        }

        using var doc = JsonDocument.Parse(await antwort.Content.ReadAsStringAsync(ct));
        if (Hydro.Feld(doc.RootElement, "errors") is { ValueKind: JsonValueKind.Array } f && f.GetArrayLength() > 0)
        {
            return null;
        }

        if (Hydro.Feld(doc.RootElement, "data") is not { } d || Hydro.Feld(d, "water") is not { } w || Hydro.Feld(w, bereich) is not { } b
            || Hydro.Feld(b, liste) is not { ValueKind: JsonValueKind.Array } l)
        {
            return null;
        }

        return [.. l.EnumerateArray().Select(x => x.Clone())];
    }

    /// <summary>Text als GraphQL-Zeichenkette.</summary>
    public static string Zeichen(string s) => JsonSerializer.Serialize(s);

    public static string Zeit(DateTimeOffset t) => Zeichen(t.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

    /// <summary>Stundenmittel einer Grösse (Q, W) einer Station ab <paramref name="ab"/>.</summary>
    public async Task<Dictionary<DateTimeOffset, double>?> StundenAsync(string stationId, string groesse, DateTimeOffset ab, int hoechstens, CancellationToken ct)
    {
        var l = await ListeAsync(
            $"{{water{{observations{{data_1hour_mean(where:{{station:{{no:{{_eq:{Zeichen(stationId)}}}}},parameterName:{{_eq:{Zeichen(groesse)}}},timestamp:{{_gte:{Zeit(ab)}}}}},limit:{hoechstens}){{timestamp value}}}}}}}}",
            "observations",
            "data_1hour_mean",
            ct);
        if (l is null)
        {
            return null;
        }

        var o = new Dictionary<DateTimeOffset, double>();
        foreach (var x in l)
        {
            if (DateTimeOffset.TryParse(Hydro.Text(x, "timestamp"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t)
                && Hydro.Feld(x, "value") is { } v && Hydro.Zahl(v) is { } z)
            {
                o[t] = z;
            }
        }

        return o;
    }
}

/// <summary>
/// Kennlinien aus der Datenplattform des BAFU (PA-09): Stundenwerte eines Jahres, Querprofile und Längenprofil der Flussvermessung.
/// Ergebnisse 20 h, Vermessungspunkte je Gewässer 30 Tage und die Stationsliste 7 Tage gemeinsam für alle Mandanten zwischengespeichert;
/// Berechnungen im Hintergrund nacheinander.
/// </summary>
internal sealed partial class Kennlinienrechner(BafuDatenplattform bafu, TimeProvider zeit, ILogger<Kennlinienrechner> log) : BackgroundService, IKennlinienrechner
{
    private static readonly TimeSpan FehlerAlter = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan StationenAlter = TimeSpan.FromDays(7);
    private static readonly TimeSpan VermessungAlter = TimeSpan.FromDays(30);
    private const double VermessungMaxM = 500;

    private readonly Channel<Station> _warteschlange = Channel.CreateBounded<Station>(new BoundedChannelOptions(200) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly ConcurrentDictionary<string, byte> _eingereiht = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (Kennliniendaten Daten, DateTimeOffset Bis)> _ergebnisse = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (IReadOnlyList<Vermessungspunkt> Punkte, DateTimeOffset Bis)> _vermessung = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _stationenSperre = new(1, 1);
    private (IReadOnlyDictionary<string, string> Gewaesser, DateTimeOffset Bis)? _stationen;

    /// <summary>Vermessungspunkt (Mitte zwischen links und rechts).</summary>
    internal sealed record Vermessungspunkt(string Gwl, int Gewiss, double Breite, double Laenge, string Abschnitt);

    public Kennliniendaten? Ergebnis(string stationId) =>
        _ergebnisse.TryGetValue(stationId, out var e) && e.Bis > zeit.GetUtcNow() ? e.Daten : null;

    public void Einreihen(Station station)
    {
        if (_eingereiht.TryAdd(station.Id, 0) && !_warteschlange.Writer.TryWrite(station))
        {
            _eingereiht.TryRemove(station.Id, out _);
        }
    }

    public async Task<Kennliniendaten> BerechnenAsync(Station station, CancellationToken ct)
    {
        Kennliniendaten d;
        var gueltig = Kennlinie.Alter;
        try
        {
            d = await RechnenAsync(station, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            Log.Fehler(log, station.Id, ex.GetType().Name);
            d = Kennliniendaten.Ohne("bafu_fehler");
            gueltig = FehlerAlter;
        }

        _ergebnisse[station.Id] = (d, zeit.GetUtcNow() + gueltig);
        Log.Berechnet(log, station.Id, d.Quelle);
        return d;
    }

    public async Task<(string Gwl, int Gewiss)?> LagepunktAsync(string stationId, double breite, double laenge, double maxM, CancellationToken ct)
    {
        try
        {
            var gewaesser = (await StationenAsync(ct)).GetValueOrDefault(stationId);
            if (string.IsNullOrEmpty(gewaesser))
            {
                return null;
            }

            var p = Naechster(await VermessungAsync(gewaesser, ct), breite, laenge, maxM);
            return p is null ? null : (p.Gwl, p.Gewiss);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var s in _warteschlange.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    if (Ergebnis(s.Id) is null)
                    {
                        using var zeitlimit = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                        zeitlimit.CancelAfter(TimeSpan.FromMinutes(3));
                        await BerechnenAsync(s, zeitlimit.Token);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    Log.Fehler(log, s.Id, ex.GetType().Name);
                }
                finally
                {
                    _eingereiht.TryRemove(s.Id, out _);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Server fährt herunter
        }
    }

    private async Task<Kennliniendaten> RechnenAsync(Station station, CancellationToken ct)
    {
        var liste = await StationenAsync(ct);
        if (!liste.TryGetValue(station.Id, out var gewaesser) || string.IsNullOrEmpty(gewaesser))
        {
            return Kennliniendaten.Ohne("station_fehlt");
        }

        var punkt = Naechster(await VermessungAsync(gewaesser, ct), station.Breite, station.Laenge, VermessungMaxM);
        if (punkt is null)
        {
            return Kennliniendaten.Ohne("keine_vermessung");
        }

        var (gwl, g) = (punkt.Gwl, punkt.Gewiss);
        var ab = zeit.GetUtcNow().AddDays(-365);
        var abfluss = await bafu.StundenAsync(station.Id, "Q", ab, 9000, ct) ?? [];
        var pegel = await bafu.StundenAsync(station.Id, "W", ab, 9000, ct) ?? [];
        var profile = abfluss.Count == 0 ? [] : await QuerprofileAsync(gwl, g, ct);
        var laengs = abfluss.Count == 0 ? [] : await LaengsprofilAsync(gwl, g, ct);
        return Fliessrechnung.Berechnen(new Kennlinienrohdaten(gwl, g, abfluss, pegel, profile, laengs));
    }

    private async Task<IReadOnlyDictionary<string, string>> StationenAsync(CancellationToken ct)
    {
        if (_stationen is { } s && s.Bis > zeit.GetUtcNow())
        {
            return s.Gewaesser;
        }

        await _stationenSperre.WaitAsync(ct);
        try
        {
            if (_stationen is { } s2 && s2.Bis > zeit.GetUtcNow())
            {
                return s2.Gewaesser;
            }

            var l = await bafu.ListeAsync("{water{observations{stations(limit:5000){no riverName}}}}", "observations", "stations", ct)
                ?? throw new HttpRequestException("Stationsliste der Datenplattform nicht lesbar");
            var o = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var x in l)
            {
                if (Hydro.Text(x, "no") is { Length: > 0 and <= 12 } no)
                {
                    o[no] = Hydro.Kuerzen(Hydro.Text(x, "riverName"), 80);
                }
            }

            _stationen = (o, zeit.GetUtcNow() + StationenAlter);
            return o;
        }
        finally
        {
            _stationenSperre.Release();
        }
    }

    private async Task<IReadOnlyList<Vermessungspunkt>> VermessungAsync(string gewaesser, CancellationToken ct)
    {
        if (_vermessung.TryGetValue(gewaesser, out var v) && v.Bis > zeit.GetUtcNow())
        {
            return v.Punkte;
        }

        var l = await bafu.ListeAsync(
            $"{{water{{river_profile{{benchmarks(where:{{gwlNo:{{_startswith:\"CH\"}},riverName:{{_eq:{BafuDatenplattform.Zeichen(gewaesser)}}}}},limit:10000){{gwlNo gewissAddress eastingLeft northingLeft eastingRight northingRight sectionName}}}}}}}}",
            "river_profile",
            "benchmarks",
            ct) ?? throw new HttpRequestException("Vermessungspunkte nicht lesbar");
        var o = new List<Vermessungspunkt>();
        foreach (var b in l)
        {
            if (Zahl(b, "eastingLeft") is { } el && Zahl(b, "northingLeft") is { } nl && Zahl(b, "eastingRight") is { } er && Zahl(b, "northingRight") is { } nr
                && Zahl(b, "gewissAddress") is { } g && Hydro.Text(b, "gwlNo") is { Length: > 0 } gwl)
            {
                var (breite, laenge) = Hydro.Lv95NachWgs84((el + er) / 2, (nl + nr) / 2);
                o.Add(new Vermessungspunkt(gwl, (int)g, breite, laenge, Hydro.Kuerzen(Hydro.Text(b, "sectionName"), 80)));
            }
        }

        _vermessung[gewaesser] = (o, zeit.GetUtcNow() + VermessungAlter);
        return o;
    }

    internal static Vermessungspunkt? Naechster(IReadOnlyList<Vermessungspunkt> punkte, double breite, double laenge, double maxM) =>
        punkte.Select(p => (p, d: Distanz.Meter(breite, laenge, p.Breite, p.Laenge)))
            .Where(x => x.d <= maxM)
            .OrderBy(x => x.d)
            .Select(x => x.p)
            .FirstOrDefault();

    /// <summary>Je Querprofil die neuste Vermessung, ohne Lichtraumprofile (Unterkante von Brücken) und ungültige Höhen; die zwei nächsten.</summary>
    private async Task<IReadOnlyList<Querprofil>> QuerprofileAsync(string gwl, int g, CancellationToken ct)
    {
        var l = await bafu.ListeAsync(
            $"{{water{{river_profile{{cross_sections(where:{{gwlNo:{{_eq:{BafuDatenplattform.Zeichen(gwl)}}},gewissAddress:{{_gte:{g - 300},_lt:{g + 300}}}}},limit:10000){{gewissAddress crossDistance height surveyDate sectionName pointRole}}}}}}}}",
            "river_profile",
            "cross_sections",
            ct) ?? [];
        return Querprofile(l, g);
    }

    internal static IReadOnlyList<Querprofil> Querprofile(IEnumerable<JsonElement> l, int g)
    {
        var o = new Dictionary<int, (string Datum, string Abschnitt, List<double[]> Punkte)>();
        foreach (var p in l)
        {
            if (Zahl(p, "crossDistance") is not { } x || Zahl(p, "height") is not { } z || z < 100 || Hydro.Text(p, "pointRole") == "Lichtraumprofil"
                || Zahl(p, "gewissAddress") is not { } gg)
            {
                continue;
            }

            var datum = Hydro.Text(p, "surveyDate") ?? string.Empty;
            var k = (int)gg;
            if (o.TryGetValue(k, out var bisher) && string.CompareOrdinal(bisher.Datum, datum) > 0)
            {
                continue;
            }

            if (!o.TryGetValue(k, out bisher) || string.CompareOrdinal(bisher.Datum, datum) < 0)
            {
                bisher = (datum, Hydro.Kuerzen(Hydro.Text(p, "sectionName"), 80), []);
                o[k] = bisher;
            }

            bisher.Punkte.Add([Math.Round(x, 2), Math.Round(z, 3)]);
        }

        return [.. o.OrderBy(x => Math.Abs(x.Key - g)).Take(2).Select(x => new Querprofil(
            x.Key,
            Math.Abs(x.Key - g),
            x.Value.Datum.Length >= 10 ? x.Value.Datum[..10] : x.Value.Datum,
            x.Value.Abschnitt,
            [.. x.Value.Punkte.OrderBy(p => p[0])]))];
    }

    private async Task<IReadOnlyList<Laengspunkt>> LaengsprofilAsync(string gwl, int g, CancellationToken ct)
    {
        var l = await bafu.ListeAsync(
            $"{{water{{river_profile{{longitudinal_profiles(where:{{gwlNo:{{_eq:{BafuDatenplattform.Zeichen(gwl)}}},gewissAddress:{{_gte:{g - 1500},_lt:{g + 1500}}}}},limit:10000){{gewissAddress bedWidth meanBedLevel surveyDate}}}}}}}}",
            "river_profile",
            "longitudinal_profiles",
            ct) ?? [];
        var o = new Dictionary<int, (string Datum, Laengspunkt Punkt)>();
        foreach (var p in l)
        {
            if (Zahl(p, "gewissAddress") is not { } gg || Zahl(p, "meanBedLevel") is not { } sohle)
            {
                continue;
            }

            var datum = Hydro.Text(p, "surveyDate") ?? string.Empty;
            if (o.TryGetValue((int)gg, out var bisher) && string.CompareOrdinal(bisher.Datum, datum) >= 0)
            {
                continue;
            }

            o[(int)gg] = (datum, new Laengspunkt((int)gg, Zahl(p, "bedWidth"), sohle));
        }

        return [.. o.Values.Select(x => x.Punkt).OrderBy(x => x.Gewiss)];
    }

    private static double? Zahl(JsonElement e, string name) => Hydro.Feld(e, name) is { } f ? Hydro.Zahl(f) : null;

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "Kennlinie der Station {Station} berechnet: {Quelle}")]
        public static partial void Berechnet(ILogger logger, string station, string quelle);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Kennlinie der Station {Station} nicht berechnet: {Fehler}")]
        public static partial void Fehler(ILogger logger, string station, string fehler);
    }
}

/// <summary>Abflussvorhersage des BAFU (hydrodaten.admin.ch) und Stundenwerte der letzten 13 Stunden, je Station 15 Minuten zwischengespeichert.</summary>
internal sealed class Abflussvorhersage(IHttpClientFactory http, BafuDatenplattform bafu, TimeProvider zeit) : IAbflussvorhersage
{
    public const string Basis = "https://www.hydrodaten.admin.ch/plots/q_forecast/";
    private static readonly TimeSpan Alter = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<string, (IReadOnlyDictionary<DateTimeOffset, double> Stunden, BafuVorhersage? Vorhersage, DateTimeOffset Bis)> _speicher = new(StringComparer.Ordinal);

    public async Task<(IReadOnlyDictionary<DateTimeOffset, double> Stunden, BafuVorhersage? Vorhersage)> AbrufenAsync(string stationId, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        if (_speicher.TryGetValue(stationId, out var s) && s.Bis > jetzt)
        {
            return (s.Stunden, s.Vorhersage);
        }

        if (stationId.Length is 0 or > 12 || !stationId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            return (new Dictionary<DateTimeOffset, double>(), null);
        }

        var stunden = Sicher(() => bafu.StundenAsync(stationId, "Q", jetzt.AddHours(-13), 20, ct));
        var vorhersage = Sicher(() => VorhersageAsync(stationId, ct));
        await Task.WhenAll(stunden, vorhersage);
        IReadOnlyDictionary<DateTimeOffset, double> st = stunden.Result ?? new Dictionary<DateTimeOffset, double>();
        _speicher[stationId] = (st, vorhersage.Result, jetzt + Alter);
        return (st, vorhersage.Result);
    }

    private static async Task<T?> Sicher<T>(Func<Task<T?>> abruf)
        where T : class
    {
        try
        {
            return await abruf();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
    }

    private async Task<BafuVorhersage?> VorhersageAsync(string stationId, CancellationToken ct)
    {
        var client = http.CreateClient(Hydro.HttpClientName);
        using var antwort = await client.GetAsync(new Uri($"{Basis}{stationId}_q_forecast_de.json"), ct);
        if (!antwort.IsSuccessStatusCode)
        {
            return null;
        }

        using var doc = JsonDocument.Parse(await antwort.Content.ReadAsStringAsync(ct));
        return Lesen(doc.RootElement);
    }

    /// <summary>Spuren «Median», «Gemessen» und «Min. / Max.» der Vorhersage; Ausgabe = letzter Messwert.</summary>
    internal static BafuVorhersage? Lesen(JsonElement wurzel)
    {
        if (Hydro.Feld(wurzel, "plot") is not { } plot || Hydro.Feld(plot, "data") is not { ValueKind: JsonValueKind.Array } spuren)
        {
            return null;
        }

        var median = new SortedDictionary<DateTimeOffset, double>();
        var gemessen = new SortedDictionary<DateTimeOffset, double>();
        var tief = new Dictionary<DateTimeOffset, double>();
        var hoch = new Dictionary<DateTimeOffset, double>();
        foreach (var s in spuren.EnumerateArray())
        {
            var name = Hydro.Text(s, "name") ?? string.Empty;
            if (Hydro.Feld(s, "x") is not { ValueKind: JsonValueKind.Array } xs || Hydro.Feld(s, "y") is not { ValueKind: JsonValueKind.Array } ys)
            {
                continue;
            }

            var n = Math.Min(xs.GetArrayLength(), ys.GetArrayLength());
            for (var i = 0; i < n; i++)
            {
                if (!DateTimeOffset.TryParse(xs[i].ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) || Hydro.Zahl(ys[i]) is not { } y)
                {
                    continue;
                }

                if (name == "Median")
                {
                    median[t] = y;
                }
                else if (name == "Gemessen")
                {
                    gemessen[t] = y;
                }
                else if (name.StartsWith("Min", StringComparison.Ordinal))
                {
                    tief[t] = Math.Min(tief.GetValueOrDefault(t, y), y);
                    hoch[t] = Math.Max(hoch.GetValueOrDefault(t, y), y);
                }
            }
        }

        if (median.Count == 0)
        {
            return null;
        }

        var ausgabe = gemessen.Count > 0 ? gemessen.Keys.Max() : median.Keys.Min();
        return new BafuVorhersage(ausgabe, [.. median.Select(m => new Abflusspunkt(
            m.Key, Math.Round(m.Value, 1), Math.Round(tief.GetValueOrDefault(m.Key, m.Value), 1), Math.Round(hoch.GetValueOrDefault(m.Key, m.Value), 1)))]);
    }
}
