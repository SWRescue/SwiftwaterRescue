using System.Net;
using System.Text.Json;
using Swiftwater.Geodaten.Application;
using Swiftwater.Geodaten.Domain;

namespace Swiftwater.Geodaten.Infrastructure.Quellen;

/// <summary>Abfrage eines Overpass-Servers (POST data=…), Antwort als Elemente.</summary>
internal sealed class OverpassClient(IHttpClientFactory fabrik) : IOverpass
{
    public const string HttpClientName = "overpass";

    public async Task<IReadOnlyList<OsmElement>> AbfragenAsync(string server, string abfrage, CancellationToken ct)
    {
        var client = fabrik.CreateClient(HttpClientName);
        try
        {
            using var antwort = await client.PostAsync(server, new FormUrlEncodedContent([new("data", abfrage)]), ct);
            if (antwort.StatusCode != HttpStatusCode.OK)
            {
                throw new QuellenException($"HTTP {(int)antwort.StatusCode}");
            }

            await using var strom = await antwort.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(strom, cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("elements", out var elemente) || elemente.ValueKind != JsonValueKind.Array)
            {
                throw new QuellenException("Ungültige Antwort");
            }

            return [.. elemente.EnumerateArray().Select(Element).Where(e => e is not null).Select(e => e!)];
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new QuellenException("Zeitüberschreitung", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new QuellenException(ex.Message.Length > 150 ? ex.Message[..150] : ex.Message, ex);
        }
        catch (JsonException ex)
        {
            throw new QuellenException("Ungültige Antwort (kein JSON)", ex);
        }
    }

    private static OsmElement? Element(JsonElement e)
    {
        var typ = GeoJson.Text(e, "type");
        if (typ is not ("node" or "way" or "relation") || GeoJson.Zahl(e, "id") is not { } id)
        {
            return null;
        }

        var merkmale = e.TryGetProperty("tags", out var t) ? GeoJson.Merkmale(t) : new Dictionary<string, string>();
        Punkt? lage = null;
        if (Lesen(e) is { } p)
        {
            lage = p;
        }
        else if (e.TryGetProperty("center", out var c) && Lesen(c) is { } m)
        {
            lage = m;
        }

        var geometrie = new List<Punkt>();
        if (e.TryGetProperty("geometry", out var g) && g.ValueKind == JsonValueKind.Array)
        {
            foreach (var q in g.EnumerateArray())
            {
                if (Lesen(q) is not { } punkt)
                {
                    return null;
                }

                geometrie.Add(punkt);
            }
        }

        return new OsmElement(typ, id, merkmale, lage, geometrie);
    }

    private static Punkt? Lesen(JsonElement e) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty("lat", out var la) && e.TryGetProperty("lon", out var lo)
            && la.TryGetDouble(out var b) && lo.TryGetDouble(out var l) && new Punkt(b, l) is { Gueltig: true } p
            ? p
            : null;
}
