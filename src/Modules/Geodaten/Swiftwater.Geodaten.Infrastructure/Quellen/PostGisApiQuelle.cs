using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Swiftwater.Geodaten.Application;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Geodaten.Domain;

namespace Swiftwater.Geodaten.Infrastructure.Quellen;

/// <summary>PostGIS-API (POST /api/v1/layers/{layer}/query, Header X-API-Key, Seiten über offset und numberMatched).</summary>
internal sealed class PostGisApiQuelle(IHttpClientFactory fabrik, IOptions<GeodatenKonfiguration> optionen) : IDatenbankquelle
{
    public const string HttpClientName = "postgis-api";

    private static readonly string[] Pflicht = ["waterway", "name"];

    private PostGisApiKonfiguration K => optionen.Value.PostGisApi;

    public Quelle Art => Quelle.PostGisApi;

    public bool Eingerichtet => Uri.TryCreate(K.Adresse, UriKind.Absolute, out var u) && u.Scheme is "https" or "http" && K.Layer.Length > 0;

    public DatenbankquelleDto Beschreibung(bool an) =>
        new(Eingerichtet, an, K.Adresse.Length > 0 ? K.Adresse : null, K.Layer, K.ObjektLayer, K.Schluessel.Length > 0);

    public async Task<IReadOnlyList<Gewaesserlinie>> LinienAsync(Ausschnitt a, CancellationToken ct)
    {
        var q = new JsonObject
        {
            ["filters"] = new JsonArray(new JsonObject { ["column"] = "waterway", ["op"] = "in", ["value"] = "river,stream,canal" }),
            ["properties"] = new JsonArray("waterway", "name"),
            ["srid"] = 4326,
            ["precision"] = 7,
            ["limit"] = Gewaessernetz.MaxWege,
        };
        var (s, w, n, o) = a.Begrenzung();
        q["bbox"] = new JsonArray(w, s, o, n);
        if (a.Radius is { } r)
        {
            q["spatial"] = new JsonObject
            {
                ["geometry"] = new JsonObject { ["type"] = "Point", ["coordinates"] = new JsonArray(a.Laenge, a.Breite) },
                ["srid"] = 4326,
                ["relation"] = "dwithin",
                ["distance"] = r,
                ["geography"] = true,
            };
        }

        var linien = new List<Gewaesserlinie>();
        await SeitenAsync(K.Layer, q, Gewaessernetz.MaxWege, 50, f =>
        {
            var p = f.TryGetProperty("properties", out var pr) ? pr : default;
            if (f.TryGetProperty("geometry", out var g) && GeoJson.Geometrie(g) is { Typ: "LineString" or "MultiLineString" } geo)
            {
                linien.Add(new Gewaesserlinie(GeoJson.Zahl(f, "id"), GeoJson.Text(p, "waterway") ?? "", GeoJson.Text(p, "name"), geo.Teile));
            }
        }, "Gewässer", ct);
        return linien;
    }

    public async Task<IReadOnlyList<ObjektAmGewaesser>> ObjekteAsync((double Sued, double West, double Nord, double Ost) r, CancellationToken ct)
    {
        var q = new JsonObject
        {
            ["properties"] = new JsonArray("osm_type", "osm_id", "kind", "name", "water", "tags"),
            ["srid"] = 4326,
            ["precision"] = 7,
            ["limit"] = Objektarten.MaxJeKachel,
            ["bbox"] = new JsonArray(r.West, r.Sued, r.Ost, r.Nord),
        };
        var objekte = new List<ObjektAmGewaesser>();
        var nr = 0;
        await SeitenAsync(K.ObjektLayer, q, Objektarten.MaxJeKachel, 20, f =>
        {
            nr++;
            var p = f.TryGetProperty("properties", out var pr) ? pr : default;
            var typ = GeoJson.Text(p, "osm_type");
            var id = GeoJson.Zahl(p, "osm_id");
            var referenz = typ is { Length: > 0 } && id is not null ? $"{char.ToUpperInvariant(typ[0])}{id}" : $"X{GeoJson.Text(f, "id") ?? nr.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            var tags = p.ValueKind == JsonValueKind.Object && p.TryGetProperty("tags", out var t) ? GeoJson.Merkmale(t) : new Dictionary<string, string>();
            if (Objektarten.Objekt(referenz, GeoJson.Text(p, "kind") ?? "", GeoJson.Text(p, "name"), GeoJson.Text(p, "water"), tags,
                    f.TryGetProperty("geometry", out var g) ? GeoJson.Geometrie(g) : null) is { } o)
            {
                objekte.Add(o);
            }
        }, "Objekte", ct);
        return objekte;
    }

    public async Task<QuellentestDto> TestenAsync(Punkt punkt, CancellationToken ct)
    {
        var uhr = Stopwatch.StartNew();
        string? version = null;
        int? srid = null;
        string? hinweis = null;
        try
        {
            using (var h = await AnfrageAsync(HttpMethod.Get, "/health", null, ohneSchluessel: true, ct))
            {
                version = GeoJson.Text(h.RootElement, "version");
            }

            using (var m = await AnfrageAsync(HttpMethod.Get, "/api/v1/layers/" + Uri.EscapeDataString(K.Layer), null, false, ct))
            {
                srid = (int?)GeoJson.Zahl(m.RootElement, "srid");
                var eigenschaften = m.RootElement.TryGetProperty("properties", out var ps) && ps.ValueKind == JsonValueKind.Array
                    ? ps.EnumerateArray().Select(x => GeoJson.Text(x, "name")).OfType<string>().ToHashSet()
                    : [];
                var fehlend = Pflicht.Where(x => !eigenschaften.Contains(x)).ToList();
                if (fehlend.Count > 0)
                {
                    throw new QuellenException("Layer ohne Eigenschaft " + string.Join(", ", fehlend));
                }

                if (GeoJson.Text(m.RootElement, "idColumn") is null)
                {
                    hinweis = "Layer ohne idColumn: die Wege erhalten eigene IDs";
                }
            }

            var abfrage = Stopwatch.StartNew();
            var wege = Gewaessernetz.AusLinien(await LinienAsync(Ausschnitt.Umkreis(5000, punkt.Breite, punkt.Laenge).Wert, ct));
            return new QuellentestDto(true, null, hinweis, version, srid, null, wege.Count, PostGisQuelle.Namen(wege), (int)uhr.ElapsedMilliseconds, (int)abfrage.ElapsedMilliseconds);
        }
        catch (QuellenException ex)
        {
            return new QuellentestDto(false, ex.Message, hinweis, version, srid, null, 0, [], (int)uhr.ElapsedMilliseconds, null);
        }
    }

    private async Task SeitenAsync(string layer, JsonObject q, int max, int seitenMax, Action<JsonElement> je, string was, CancellationToken ct)
    {
        var pfad = "/api/v1/layers/" + Uri.EscapeDataString(layer) + "/query";
        var versatz = 0;
        long? alle = null;
        for (var seite = 0; seite < seitenMax; seite++)
        {
            q["offset"] = versatz;
            q["count"] = alle is null;
            using var j = await AnfrageAsync(HttpMethod.Post, pfad, q, false, ct);
            if (!j.RootElement.TryGetProperty("features", out var features) || features.ValueKind != JsonValueKind.Array)
            {
                throw new QuellenException("Ungültige Antwort (keine FeatureCollection)");
            }

            if (alle is null)
            {
                alle = GeoJson.Zahl(j.RootElement, "numberMatched") ?? features.GetArrayLength();
                if (alle > max)
                {
                    throw new QuellenException($"Zu viele {was} im Ausschnitt");
                }
            }

            foreach (var f in features.EnumerateArray())
            {
                je(f);
            }

            versatz += features.GetArrayLength();
            if (features.GetArrayLength() == 0 || versatz >= alle)
            {
                break;
            }
        }

        if (versatz < alle)
        {
            throw new QuellenException($"Unvollständige Antwort ({versatz} von {alle} {was})");
        }
    }

    private async Task<JsonDocument> AnfrageAsync(HttpMethod methode, string pfad, JsonObject? inhalt, bool ohneSchluessel, CancellationToken ct)
    {
        var client = fabrik.CreateClient(HttpClientName);
        using var anfrage = new HttpRequestMessage(methode, K.Adresse.TrimEnd('/') + pfad);
        anfrage.Headers.Accept.ParseAdd("application/json, application/geo+json");
        if (!ohneSchluessel && K.Schluessel.Length > 0)
        {
            anfrage.Headers.Add("X-API-Key", K.Schluessel);
        }

        if (inhalt is not null)
        {
            anfrage.Content = JsonContent.Create(inhalt);
        }

        try
        {
            using var antwort = await client.SendAsync(anfrage, ct);
            var text = await antwort.Content.ReadAsStringAsync(ct);
            JsonDocument? doc = null;
            try
            {
                doc = JsonDocument.Parse(text);
            }
            catch (JsonException)
            {
            }

            if (antwort.StatusCode != HttpStatusCode.OK)
            {
                var detail = doc is null ? "" : string.Join(": ", new[] { GeoJson.Text(doc.RootElement, "title"), GeoJson.Text(doc.RootElement, "detail") }.Where(x => x is not null));
                doc?.Dispose();
                var code = (int)antwort.StatusCode;
                var grund = code switch
                {
                    401 => " (API-Key fehlt oder ist ungültig)",
                    403 => " (keine Berechtigung für den Layer)",
                    404 => " (Layer oder Adresse nicht gefunden)",
                    _ => "",
                };
                var m = $"HTTP {code}{grund}" + (detail.Length > 0 ? $" – {detail}" : "");
                throw new QuellenException(m.Length > 200 ? m[..200] : m);
            }

            return doc ?? throw new QuellenException("Ungültige Antwort (kein JSON)");
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new QuellenException("Zeitüberschreitung", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new QuellenException(ex.Message.Length > 150 ? ex.Message[..150] : ex.Message, ex);
        }
    }
}
