using System.Globalization;
using System.Text.Json;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Infrastructure.Quellen;

/// <summary>Gemeinsame Hilfen der Quellen.</summary>
internal static class Hydro
{
    public const string HttpClientName = "umwelt.hydro";

    /// <summary>Ältere Messwerte gelten als nicht aktuell.</summary>
    public static readonly TimeSpan Alter = TimeSpan.FromDays(1);

    public static string Kuerzen(string? s, int n)
    {
        s = (s ?? string.Empty).Trim();
        return s.Length > n ? s[..n] : s;
    }

    public static double? Zahl(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Number => e.GetDouble(),
        JsonValueKind.String => ZahlAmAnfang(e.GetString()),
        _ => null,
    };

    /// <summary>Zahl am Anfang eines Texts wie «12.3 m3/s».</summary>
    public static double? ZahlAmAnfang(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return null;
        }

        s = s.TrimStart();
        var n = 0;
        while (n < s.Length && (char.IsAsciiDigit(s[n]) || s[n] == '.' || (n == 0 && s[n] == '-')))
        {
            n++;
        }

        return double.TryParse(s.AsSpan(0, n), NumberStyles.Float, CultureInfo.InvariantCulture, out var z) ? z : null;
    }

    public static JsonElement? Feld(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var f) && f.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined ? f : null;

    public static string? Text(JsonElement e, string name) => Feld(e, name) is { } f
        ? f.ValueKind == JsonValueKind.String ? f.GetString() : f.ToString()
        : null;

    /// <summary>LV95 (E, N) nach WGS84 (Näherung von swisstopo, Genauigkeit rund 1 m).</summary>
    public static (double Breite, double Laenge) Lv95NachWgs84(double e, double n)
    {
        var y = (e - 2600000) / 1e6;
        var x = (n - 1200000) / 1e6;
        var lo = 2.6779094 + (4.728982 * y) + (0.791484 * y * x) + (0.1306 * y * x * x) - (0.0436 * y * y * y);
        var la = 16.9023892 + (3.238272 * x) - (0.270978 * y * y) - (0.002528 * x * x) - (0.0447 * y * y * x) - (0.0140 * x * x * x);
        return (Math.Round(la * 100 / 36, 6), Math.Round(lo * 100 / 36, 6));
    }

    public static Messwerte Setzen(Messwerte w, string groesse, double wert, DateTimeOffset messzeit)
    {
        wert = Math.Round(wert, 4);
        w = groesse switch
        {
            "abfluss" => w with { Abfluss = wert },
            "pegelmuem" => w with { PegelMeereshoehe = wert },
            "pegel" => w with { Pegel = wert },
            "temperatur" => w with { Temperatur = wert },
            _ => w,
        };
        return w with { Messzeit = w.Messzeit is { } m && m > messzeit ? m : messzeit };
    }
}

/// <summary>
/// Schnittstelle api.existenz.ch: stellt die offenen Daten des BAFU bereit (Abfluss, Pegel, Wassertemperatur, ohne Gefahrenstufe).
/// Stationsliste eine Woche zwischengespeichert, Messwerte aller Stationen in einem Abruf.
/// </summary>
internal sealed class ExistenzQuelle(IHttpClientFactory http, TimeProvider zeit) : IHydroquelle
{
    private const string Basis = "https://api.existenz.ch/apiv1/hydro/";
    private const string Kennung = "app=swiftwater.rescue&version=1.0";
    private Dictionary<string, Station>? _stationen;
    private DateTimeOffset _stationenZeit;

    public string Name => "schnittstelle";

    public bool Eingeschaltet(UmweltKonfiguration k) => k.Schnittstelle;

    public async Task<(Dictionary<string, Station> Stationen, Dictionary<string, Messwerte> Werte)?> AbrufenAsync(CancellationToken ct)
    {
        var client = http.CreateClient(Hydro.HttpClientName);
        var jetzt = zeit.GetUtcNow();
        if (_stationen is null || jetzt - _stationenZeit > TimeSpan.FromDays(7))
        {
            using var orte = JsonDocument.Parse(await client.GetStringAsync(new Uri(Basis + "locations?" + Kennung), ct));
            var neu = Stationen(orte.RootElement);
            if (neu.Count > 0)
            {
                _stationen = neu;
                _stationenZeit = jetzt;
            }
        }

        if (_stationen is null)
        {
            return null;
        }

        using var neueste = JsonDocument.Parse(await client.GetStringAsync(new Uri(Basis + "latest?" + Kennung), ct));
        var werte = Werte(neueste.RootElement, jetzt);
        return werte is null ? null : (_stationen, werte);
    }

    internal static Dictionary<string, Station> Stationen(JsonElement wurzel)
    {
        var o = new Dictionary<string, Station>();
        if (Hydro.Feld(wurzel, "payload") is not { ValueKind: JsonValueKind.Object } payload)
        {
            return o;
        }

        foreach (var eintrag in payload.EnumerateObject())
        {
            if (Hydro.Feld(eintrag.Value, "details") is not { } d || Hydro.Feld(d, "lat") is not { } la || Hydro.Feld(d, "lon") is not { } lo
                || Hydro.Zahl(la) is not { } breite || Hydro.Zahl(lo) is not { } laenge)
            {
                continue;
            }

            var id = Hydro.Text(d, "id") ?? eintrag.Name;
            if (!Station.IdGueltig(id))
            {
                continue;
            }

            o[id] = new Station(id, Hydro.Kuerzen(Hydro.Text(d, "name") ?? id, 80), Hydro.Kuerzen(Hydro.Text(d, "water-body-name"), 80),
                Hydro.Text(d, "water-body-type") == "lake", breite, laenge);
        }

        return o;
    }

    internal static Dictionary<string, Messwerte>? Werte(JsonElement wurzel, DateTimeOffset jetzt)
    {
        if (Hydro.Feld(wurzel, "payload") is not { ValueKind: JsonValueKind.Array } payload)
        {
            return null;
        }

        var alt = jetzt - Hydro.Alter;
        var o = new Dictionary<string, Messwerte>();
        foreach (var r in payload.EnumerateArray())
        {
            var loc = Hydro.Text(r, "loc") ?? string.Empty;
            var par = Hydro.Text(r, "par") ?? string.Empty;
            if (loc.Length == 0 || Hydro.Feld(r, "val") is not { } v || Hydro.Zahl(v) is not { } wert
                || Hydro.Feld(r, "timestamp") is not { } t || Hydro.Zahl(t) is not { } ts)
            {
                continue;
            }

            var messzeit = DateTimeOffset.FromUnixTimeSeconds((long)ts);
            if (messzeit < alt)
            {
                continue;
            }

            var groesse = par switch
            {
                "flow" or "flow_ls" => "abfluss",
                "height" => "pegelmuem",
                "height_abs" => "pegel",
                "temperature" => "temperatur",
                _ => null,
            };
            if (groesse is null)
            {
                continue;
            }

            var w = o.TryGetValue(loc, out var bisher) ? bisher : Messwerte.Leer;
            if (par == "flow_ls")
            {
                if (w.Abfluss is not null)
                {
                    continue;
                }

                wert /= 1000;
            }

            o[loc] = Hydro.Setzen(w, groesse, wert, messzeit);
        }

        return o;
    }
}

/// <summary>
/// Daten der Karte auf hydrodaten.admin.ch (keine dokumentierte Schnittstelle): Abfluss und Pegel mit Gefahrenstufe und Einordnung,
/// dazu die Wassertemperatur. Koordinaten in LV95.
/// </summary>
internal sealed class HydrodatenQuelle(IHttpClientFactory http, TimeProvider zeit) : IHydroquelle
{
    private const string Basis = "https://www.hydrodaten.admin.ch/web-hydro-maps/";

    public string Name => "webseite";

    public bool Eingeschaltet(UmweltKonfiguration k) => k.Webseite;

    public async Task<(Dictionary<string, Station> Stationen, Dictionary<string, Messwerte> Werte)?> AbrufenAsync(CancellationToken ct)
    {
        var client = http.CreateClient(Hydro.HttpClientName);
        var stationen = new Dictionary<string, Station>();
        var werte = new Dictionary<string, Messwerte>();
        foreach (var datei in new[] { "pq", "temperature" })
        {
            using var doc = JsonDocument.Parse(await client.GetStringAsync(new Uri($"{Basis}hydro_sensor_{datei}.geojson"), ct));
            if (!Lesen(doc.RootElement, datei == "temperature", zeit.GetUtcNow(), stationen, werte))
            {
                return null;
            }
        }

        return stationen.Count > 0 ? (stationen, werte) : null;
    }

    internal static bool Lesen(JsonElement wurzel, bool temperatur, DateTimeOffset jetzt, Dictionary<string, Station> stationen, Dictionary<string, Messwerte> werte)
    {
        if (Hydro.Feld(wurzel, "features") is not { ValueKind: JsonValueKind.Array } features)
        {
            return false;
        }

        var legende = Hydro.Feld(wurzel, "meta") is { } meta && Hydro.Feld(meta, "de") is { } de && Hydro.Feld(de, "legend") is { } l ? l : (JsonElement?)null;
        var alt = jetzt - Hydro.Alter;
        foreach (var f in features.EnumerateArray())
        {
            if (Hydro.Feld(f, "properties") is not { } p || Hydro.Feld(f, "geometry") is not { } g || Hydro.Feld(g, "coordinates") is not { ValueKind: JsonValueKind.Array } c
                || c.GetArrayLength() < 2 || Hydro.Zahl(c[0]) is not { } ost || Hydro.Zahl(c[1]) is not { } nord)
            {
                continue;
            }

            var id = Hydro.Text(p, "key") ?? string.Empty;
            if (!Station.IdGueltig(id))
            {
                continue;
            }

            if (!stationen.ContainsKey(id))
            {
                var (breite, laenge) = Hydro.Lv95NachWgs84(ost, nord);
                var gewaesser = Hydro.Kuerzen(Hydro.Text(p, "hydro_body_name"), 80);
                var label = (Hydro.Text(p, "label") ?? Hydro.Text(p, "name") ?? id).Trim();
                var name = gewaesser.Length > 0 && label.StartsWith(gewaesser + " - ", StringComparison.Ordinal) ? label[(gewaesser.Length + 3)..] : label;
                var see = Hydro.Text(p, "kind") == "lake" || (Hydro.Text(p, "icon") ?? string.Empty).StartsWith("lake", StringComparison.Ordinal);
                stationen[id] = new Station(id, Hydro.Kuerzen(name, 80), gewaesser, see, breite, laenge);
            }

            if (!string.IsNullOrEmpty(Hydro.Text(p, "failure_text")))
            {
                continue;
            }

            var w = werte.TryGetValue(id, out var bisher) ? bisher : Messwerte.Leer;
            void Setzen(string groesse, double? wert, string? zeitText)
            {
                if (wert is { } x && DateTimeOffset.TryParse(zeitText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) && t >= alt)
                {
                    w = Hydro.Setzen(w, groesse, x, t.ToUniversalTime());
                }
            }

            if (temperatur)
            {
                Setzen("temperatur", Hydro.Feld(p, "last_value") is { } lv ? Hydro.Zahl(lv) : null, Hydro.Text(p, "last_measured_at"));
            }
            else
            {
                var qText = Hydro.Text(p, "sensor_discharge_last_value") ?? string.Empty;
                var q = Hydro.ZahlAmAnfang(qText);
                Setzen("abfluss", q is { } qq && qText.EndsWith("l/s", StringComparison.Ordinal) ? qq / 1000 : q, Hydro.Text(p, "sensor_discharge_measured_at"));
                var hText = Hydro.Text(p, "sensor_waterlevel_last_value") ?? string.Empty;
                Setzen(hText.Contains("ü.M", StringComparison.Ordinal) ? "pegelmuem" : "pegel", Hydro.ZahlAmAnfang(hText), Hydro.Text(p, "sensor_waterlevel_measured_at"));

                // Gefahrenstufe 1–5 aus den Schwellen wl_1 … wl_4 (gleiche Grösse wie der Hauptwert)
                var masl = Hydro.Text(p, "metric") == "masl";
                if ((masl ? w.PegelMeereshoehe : w.Abfluss) is { } hauptwert)
                {
                    var stufe = 1;
                    var schwellen = false;
                    var liste = new List<double>();
                    for (var i = 1; i <= 4; i++)
                    {
                        var sText = Hydro.Text(p, $"wl_{i}");
                        if (Hydro.ZahlAmAnfang(sText) is not { } s)
                        {
                            continue;
                        }

                        schwellen = true;
                        if (sText!.EndsWith("l/s", StringComparison.Ordinal))
                        {
                            s /= 1000;
                        }

                        liste.Add(s);
                        if (hauptwert >= s)
                        {
                            stufe = i + 1;
                        }
                    }

                    if (schwellen)
                    {
                        w = w with { Gefahrenstufe = stufe, AbflussSchwellen = masl ? null : liste };
                    }
                }

                var icon = Hydro.Text(p, "icon") ?? string.Empty;
                if (w.Messzeit is not null && legende is { } leg && icon.Length > 0 && char.IsAsciiDigit(icon[^1]) && icon.Contains("level_", StringComparison.Ordinal)
                    && Hydro.Text(leg, "level_" + icon[^1]) is { } einordnung)
                {
                    w = w with { Einordnung = Hydro.Kuerzen(einordnung, 30) };
                }
            }

            if (w.Vorhanden || w.Gefahrenstufe is not null)
            {
                werte[id] = w;
            }
        }

        return true;
    }
}
