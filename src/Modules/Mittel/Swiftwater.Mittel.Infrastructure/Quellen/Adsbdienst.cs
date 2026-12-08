using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Swiftwater.Mittel.Application;
using Swiftwater.Mittel.Contracts;
using Swiftwater.Mittel.Domain;

namespace Swiftwater.Mittel.Infrastructure.Quellen;

/// <summary>
/// Offene ADS-B-Daten von adsb.fi und adsb.lol (gratis, ohne Schlüssel) für den ganzen Server: je Kreis wird die erste
/// antwortende Quelle genommen und die Antwort kurz zwischengespeichert; die Positionen werden für die Spuren gemerkt.
/// Nach einem Fehlschlag aller Quellen 20 Sekunden Pause.
/// </summary>
internal sealed class Adsbdienst(IHttpClientFactory http, TimeProvider zeit, ILogger<Adsbdienst> log) : IAdsbQuelle
{
    public const string HttpClientName = "mittel.adsb";

    private const int MaxSpur = 120;
    private const int MaxLuftfahrzeuge = 5000;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan SpurDauer = TimeSpan.FromMinutes(60);

    private readonly Lock _sperre = new();
    private readonly Dictionary<string, (DateTimeOffset Zeit, IReadOnlyList<Luftfahrzeug> Liste)> _zwischenspeicher = [];
    private readonly Dictionary<string, List<SpurpunktDto>> _spuren = [];
    private readonly Dictionary<string, AdsbQuellenstandDto> _stand = [];
    private DateTimeOffset? _fehlschlag;
    private DateTimeOffset? _abgerufen;

    public async Task<Adsbstand> AbfragenAsync(IReadOnlyList<Kreis> kreise, IReadOnlyList<string> quellen, int zwischenspeicherS, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var ttl = TimeSpan.FromSeconds(Math.Clamp(zwischenspeicherS, 2, 120));
        var alle = new Dictionary<string, Luftfahrzeug>();
        var erreichbar = true;
        foreach (var k in kreise)
        {
            var nm = Seemeilen(k.RadiusM);
            var schluessel = string.Create(CultureInfo.InvariantCulture, $"{string.Join(',', quellen)}|{k.Breite:F3}|{k.Laenge:F3}|{nm}");
            IReadOnlyList<Luftfahrzeug>? liste;
            var pause = false;
            lock (_sperre)
            {
                var vorhanden = _zwischenspeicher.TryGetValue(schluessel, out var z);
                liste = vorhanden && jetzt - z.Zeit < ttl ? z.Liste : null;
                if (liste is null && _fehlschlag is { } f && jetzt - f < Pause)
                {
                    // Während der Pause die letzte bekannte Antwort, ohne die Quellen erneut zu fragen
                    pause = true;
                    erreichbar = false;
                    liste = vorhanden ? z.Liste : null;
                }
            }

            if (liste is null && !pause)
            {
                liste = await AbrufenAsync(k, nm, quellen, ct);
                lock (_sperre)
                {
                    if (liste is null)
                    {
                        _fehlschlag = zeit.GetUtcNow();
                        erreichbar = false;
                    }
                    else
                    {
                        _fehlschlag = null;
                        _abgerufen = zeit.GetUtcNow();
                        Aufraeumen(jetzt);
                        _zwischenspeicher[schluessel] = (zeit.GetUtcNow(), liste);
                        Merken(liste);
                    }
                }
            }

            foreach (var lf in liste ?? [])
            {
                if (!alle.TryGetValue(lf.Hex, out var bisher) || bisher.Gesehen < lf.Gesehen)
                {
                    alle[lf.Hex] = lf;
                }
            }
        }

        lock (_sperre)
        {
            return new Adsbstand([.. alle.Values], _abgerufen, erreichbar);
        }
    }

    public IReadOnlyList<SpurpunktDto> Spur(string hex, DateTimeOffset seit)
    {
        lock (_sperre)
        {
            return _spuren.TryGetValue(hex, out var s) ? [.. s.Where(p => p.Zeit >= seit)] : [];
        }
    }

    public IReadOnlyList<AdsbQuellenstandDto> Stand()
    {
        lock (_sperre)
        {
            return [.. Helikoptereinstellungen.BekannteQuellen.Select(q => _stand.TryGetValue(q, out var s) ? s : new AdsbQuellenstandDto(q, null, null, 0, null, null))];
        }
    }

    /// <summary>Radius in Seemeilen, aufgerundet auf 5, höchstens 250.</summary>
    internal static int Seemeilen(double radiusM) => Math.Clamp((int)Math.Ceiling(radiusM / 1852 / 5) * 5, 5, 250);

    internal static string Adresse(string quelle, Kreis k, int nm) => quelle switch
    {
        "adsbfi" => string.Create(CultureInfo.InvariantCulture, $"https://opendata.adsb.fi/api/v3/lat/{k.Breite:F4}/lon/{k.Laenge:F4}/dist/{nm}"),
        "adsblol" => string.Create(CultureInfo.InvariantCulture, $"https://api.adsb.lol/v2/point/{k.Breite:F4}/{k.Laenge:F4}/{nm}"),
        _ => throw new ArgumentOutOfRangeException(nameof(quelle), quelle, "Unbekannte Quelle."),
    };

    /// <summary>Antwort im Format von readsb/tar1090 (adsb.fi, adsb.lol) lesen; Einheiten nach SI.</summary>
    internal static List<Luftfahrzeug>? Lesen(JsonElement wurzel, DateTimeOffset jetzt)
    {
        if (wurzel.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!wurzel.TryGetProperty("ac", out var ac) && !wurzel.TryGetProperty("aircraft", out ac))
        {
            return null;
        }

        if (ac.ValueKind != JsonValueKind.Array)
        {
            return ac.ValueKind == JsonValueKind.Null ? [] : null;
        }

        var basis = wurzel.TryGetProperty("now", out var n) && n.TryGetDouble(out var ms) && ms > 1e12 ? DateTimeOffset.FromUnixTimeMilliseconds((long)ms) : jetzt;
        var liste = new List<Luftfahrzeug>();
        foreach (var a in ac.EnumerateArray().Take(MaxLuftfahrzeuge))
        {
            var hex = Text(a, "hex")?.TrimStart('~').ToLowerInvariant();
            if (string.IsNullOrEmpty(hex) || hex.Length > 10 || Zahl(a, "lat") is not { } b || Zahl(a, "lon") is not { } l || Math.Abs(b) > 90 || Math.Abs(l) > 180)
            {
                continue;
            }

            var amBoden = a.TryGetProperty("alt_baro", out var alt) && alt.ValueKind == JsonValueKind.String && alt.GetString() == "ground";
            var hoeheFt = amBoden ? null : Zahl(a, "alt_baro") ?? Zahl(a, "alt_geom");
            var alter = Zahl(a, "seen_pos") ?? Zahl(a, "seen") ?? 0;
            liste.Add(new Luftfahrzeug(
                hex,
                Kurz(Text(a, "flight")),
                Kurz(Text(a, "r")),
                Kurz(Text(a, "t")),
                Kurz(Text(a, "desc"), 60),
                Kurz(Text(a, "category")),
                Math.Round(b, 6),
                Math.Round(l, 6),
                hoeheFt is { } h ? Math.Round(h * 0.3048, 1) : null,
                amBoden,
                Zahl(a, "gs") is { } gs ? Math.Round(gs * 0.514444, 1) : null,
                Zahl(a, "track"),
                Zahl(a, "baro_rate") is { } vr ? Math.Round(vr * 0.00508, 2) : null,
                basis.AddSeconds(-Math.Clamp(alter, 0, 3600))));
        }

        return liste;
    }

    private static string? Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? Zahl(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : null;

    private static string? Kurz(string? s, int max = 20)
    {
        s = s?.Trim();
        return string.IsNullOrEmpty(s) ? null : s.Length > max ? s[..max] : s;
    }

    private async Task<IReadOnlyList<Luftfahrzeug>?> AbrufenAsync(Kreis k, int nm, IReadOnlyList<string> quellen, CancellationToken ct)
    {
        foreach (var q in quellen.Where(Helikoptereinstellungen.BekannteQuellen.Contains))
        {
            var start = zeit.GetTimestamp();
            List<Luftfahrzeug>? liste = null;
            string? fehler;
            try
            {
                using var antwort = await http.CreateClient(HttpClientName).GetAsync(Adresse(q, k, nm), HttpCompletionOption.ResponseHeadersRead, ct);
                if (antwort.IsSuccessStatusCode)
                {
                    await using var strom = await antwort.Content.ReadAsStreamAsync(ct);
                    using var doc = await JsonDocument.ParseAsync(strom, cancellationToken: ct);
                    liste = Lesen(doc.RootElement, zeit.GetUtcNow());
                    fehler = liste is null ? "keine gültige Antwort" : null;
                }
                else
                {
                    fehler = $"HTTP {(int)antwort.StatusCode}";
                }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
            {
                if (ct.IsCancellationRequested)
                {
                    throw;
                }

                fehler = e.GetType().Name;
            }

            var dauer = (int)zeit.GetElapsedTime(start).TotalMilliseconds;
            var jetzt = zeit.GetUtcNow();
            lock (_sperre)
            {
                _stand.TryGetValue(q, out var alt);
                _stand[q] = new AdsbQuellenstandDto(q, jetzt, liste is null ? alt?.Erfolgreich : jetzt, liste?.Count ?? alt?.Luftfahrzeuge ?? 0, dauer, fehler);
            }

            if (liste is not null)
            {
                return liste;
            }

            // Kein Standort im Protokoll, nur Quelle und Fehler
            log.LogWarning("ADS-B: Quelle {Quelle} ohne Antwort ({Fehler})", q, fehler);
        }

        return null;
    }

    private void Merken(IReadOnlyList<Luftfahrzeug> liste)
    {
        foreach (var lf in liste)
        {
            if (!_spuren.TryGetValue(lf.Hex, out var s))
            {
                if (_spuren.Count >= MaxLuftfahrzeuge)
                {
                    continue;
                }

                _spuren[lf.Hex] = s = [];
            }

            if (s.Count == 0 || s[^1].Zeit < lf.Gesehen)
            {
                s.Add(new SpurpunktDto(lf.Breite, lf.Laenge, lf.HoeheM, lf.Gesehen));
                if (s.Count > MaxSpur)
                {
                    s.RemoveAt(0);
                }
            }
        }
    }

    private void Aufraeumen(DateTimeOffset jetzt)
    {
        foreach (var k in _zwischenspeicher.Where(x => jetzt - x.Value.Zeit > TimeSpan.FromMinutes(10)).Select(x => x.Key).ToList())
        {
            _zwischenspeicher.Remove(k);
        }

        foreach (var (hex, s) in _spuren.ToList())
        {
            s.RemoveAll(p => jetzt - p.Zeit > SpurDauer);
            if (s.Count == 0)
            {
                _spuren.Remove(hex);
            }
        }
    }
}
