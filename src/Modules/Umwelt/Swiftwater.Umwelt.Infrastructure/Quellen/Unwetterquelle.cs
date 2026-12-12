using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Infrastructure.Quellen;

/// <summary>
/// Unwetterwarnungen von MeteoSchweiz aus dem Feed von MeteoAlarm (CC BY 4.0), für den ganzen Server zwischengespeichert:
/// höchstens alle 10 Minuten ein Abruf, nach einem Fehlschlag eine Minute Pause, die bisherigen Daten bleiben (UW-03).
/// </summary>
internal sealed class Unwetterquelle(
    IHttpClientFactory http,
    IOptions<UmweltKonfiguration> konfiguration,
    TimeProvider zeit,
    ILogger<Unwetterquelle> log) : IUnwetterQuelle, IDisposable
{
    public const string HttpClientName = "umwelt.unwetter";

    private static readonly TimeSpan Zwischenspeicher = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(1);
    private static readonly string[] Sprachen = ["de", "fr", "it", "en"];

    private readonly SemaphoreSlim _sperre = new(1, 1);
    private Unwetterdaten _daten = Unwetterdaten.Keine;
    private DateTimeOffset? _fehlschlag;
    private (DateTimeOffset? Versucht, int Millisekunden, string? Fehler) _versuch;

    public async Task<Unwetterdaten> AktuellAsync(bool frisch, CancellationToken ct)
    {
        if (!frisch && Frisch())
        {
            return _daten;
        }

        await _sperre.WaitAsync(ct);
        try
        {
            if (frisch || !Frisch())
            {
                await AbrufenAsync(ct);
            }

            return _daten;
        }
        finally
        {
            _sperre.Release();
        }
    }

    public (DateTimeOffset? Versucht, int Millisekunden, string? Fehler) Versuch() => _versuch;

    public void Dispose() => _sperre.Dispose();

    /// <summary>Feed lesen: Warnungen mit Typ, Stufe, Gültigkeit, Texten je Sprache und Warngebieten (vereinfachte Polygone).</summary>
    internal static Unwetterdaten Lesen(JsonElement wurzel, DateTimeOffset jetzt)
    {
        if (!wurzel.TryGetProperty("warnings", out var liste) || liste.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("Feed ohne Warnungen");
        }

        var warnungen = new List<Unwetterwarnung>();
        var gebiete = new Dictionary<string, Warngebiet>(StringComparer.Ordinal);
        foreach (var eintrag in liste.EnumerateArray())
        {
            if (Hydro.Feld(eintrag, "alert") is not { } a || Hydro.Text(a, "status") != "Actual" || Hydro.Text(a, "msgType") == "Cancel"
                || Hydro.Feld(a, "info") is not { ValueKind: JsonValueKind.Array } infos || infos.GetArrayLength() == 0)
            {
                continue;
            }

            var i0 = infos[0];
            var parameter = new Dictionary<string, string>(StringComparer.Ordinal);
            if (Hydro.Feld(i0, "parameter") is { ValueKind: JsonValueKind.Array } ps)
            {
                foreach (var p in ps.EnumerateArray())
                {
                    parameter[Hydro.Text(p, "valueName") ?? string.Empty] = Hydro.Text(p, "value") ?? string.Empty;
                }
            }

            var typ = Unwetter.TypZuNummer((int)(Hydro.ZahlAmAnfang(parameter.GetValueOrDefault("awareness_type")) ?? 0));
            var stufe = Unwetter.Stufe((int)(Hydro.ZahlAmAnfang(parameter.GetValueOrDefault("awareness_level")) ?? 0), Hydro.Text(i0, "severity"));
            var ende = Zeit(Hydro.Text(i0, "expires"));
            if (typ is null || stufe is null || (ende is { } e && e <= jetzt))
            {
                continue;
            }

            var texte = new Dictionary<string, Unwettertext>(StringComparer.Ordinal);
            foreach (var i in infos.EnumerateArray())
            {
                var sprache = Hydro.Kuerzen(Hydro.Text(i, "language"), 2);
                if (Sprachen.Contains(sprache) && !texte.ContainsKey(sprache))
                {
                    texte[sprache] = new Unwettertext(
                        Hydro.Kuerzen(Hydro.Text(i, "event"), 80),
                        Hydro.Kuerzen(Hydro.Text(i, "headline"), 200),
                        Hydro.Kuerzen(Hydro.Text(i, "description"), 2000),
                        Hydro.Kuerzen(Hydro.Text(i, "instruction"), 1000));
                }
            }

            if (texte.Count == 0)
            {
                continue;
            }

            var namen = new List<string>();
            var schluessel = new List<string>();
            if (Hydro.Feld(i0, "area") is { ValueKind: JsonValueKind.Array } bereiche)
            {
                foreach (var ar in bereiche.EnumerateArray())
                {
                    var name = Hydro.Kuerzen(Hydro.Text(ar, "areaDesc"), 120);
                    namen.Add(name);
                    var ringe = Ringe(ar);
                    if (ringe.Count == 0)
                    {
                        continue;
                    }

                    var k = Schluessel(ringe);
                    schluessel.Add(k);
                    gebiete.TryAdd(k, new Warngebiet(k, name, ringe));
                }
            }

            if (schluessel.Count == 0)
            {
                continue;
            }

            warnungen.Add(new Unwetterwarnung(
                Hydro.Kuerzen(Hydro.Text(a, "identifier"), 120),
                typ,
                stufe.Value,
                Zeit(Hydro.Text(i0, "onset")) ?? Zeit(Hydro.Text(i0, "effective")),
                ende,
                Hydro.Kuerzen(string.Join(", ", namen.Where(n => n.Length > 0).Distinct(StringComparer.Ordinal)), 200),
                [.. schluessel.Distinct(StringComparer.Ordinal)],
                texte));
        }

        var sortiert = warnungen.OrderByDescending(w => w.Stufe).ThenBy(w => w.Beginn ?? DateTimeOffset.MinValue).ToList();
        return new Unwetterdaten(sortiert, gebiete, jetzt, true);
    }

    private static List<IReadOnlyList<Punkt>> Ringe(JsonElement bereich)
    {
        var ringe = new List<IReadOnlyList<Punkt>>();
        if (Hydro.Feld(bereich, "polygon") is not { ValueKind: JsonValueKind.Array } polygone)
        {
            return ringe;
        }

        foreach (var p in polygone.EnumerateArray())
        {
            var punkte = new List<Punkt>();
            foreach (var paar in (p.ValueKind == JsonValueKind.String ? p.GetString() ?? string.Empty : string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var t = paar.Split(',');
                if (t.Length == 2
                    && double.TryParse(t[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var breite)
                    && double.TryParse(t[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var laenge)
                    && Math.Abs(breite) <= 90 && Math.Abs(laenge) <= 180)
                {
                    punkte.Add(new Punkt(breite, laenge));
                }
            }

            if (punkte.Count >= 3)
            {
                ringe.Add(Unwetter.Vereinfachen(punkte));
            }
        }

        return ringe;
    }

    private static string Schluessel(IEnumerable<IReadOnlyList<Punkt>> ringe)
    {
        var text = string.Join(';', ringe.Select(r => string.Join(' ', r.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Breite},{p.Laenge}")))));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];
    }

    private static DateTimeOffset? Zeit(string? s) =>
        DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var z) ? z : null;

    private bool Frisch()
    {
        var jetzt = zeit.GetUtcNow();
        return (_daten.Abgerufen is { } a && jetzt - a < Zwischenspeicher) || (_fehlschlag is { } f && jetzt - f < Pause);
    }

    private async Task AbrufenAsync(CancellationToken ct)
    {
        var k = konfiguration.Value;
        var start = zeit.GetTimestamp();
        var jetzt = zeit.GetUtcNow();
        string? fehler = null;
        if (!k.Unwetter || string.IsNullOrWhiteSpace(k.UnwetterAdresse))
        {
            fehler = "ausgeschaltet";
        }
        else
        {
            try
            {
                using var antwort = await http.CreateClient(HttpClientName).GetAsync(k.UnwetterAdresse, HttpCompletionOption.ResponseHeadersRead, ct);
                antwort.EnsureSuccessStatusCode();
                await using var strom = await antwort.Content.ReadAsStreamAsync(ct);
                using var doc = await JsonDocument.ParseAsync(strom, cancellationToken: ct);
                _daten = Lesen(doc.RootElement, jetzt);
                _fehlschlag = null;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
            {
                fehler = e.GetType().Name;
            }
        }

        if (fehler is not null)
        {
            _daten = _daten with { Erreichbar = false };
            _fehlschlag = jetzt;
            log.LogWarning("Unwetterwarnungen: Quelle ohne Antwort ({Fehler})", fehler);
        }

        _versuch = (jetzt, (int)zeit.GetElapsedTime(start).TotalMilliseconds, fehler);
    }
}
