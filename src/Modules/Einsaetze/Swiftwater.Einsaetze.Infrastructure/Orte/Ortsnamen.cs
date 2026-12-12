using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Swiftwater.Einsaetze.Application;

namespace Swiftwater.Einsaetze.Infrastructure.Orte;

/// <summary>
/// Ortschaft zu einem Punkt aus dem amtlichen Ortschaftenverzeichnis von swisstopo (geo.admin.ch, EK-05).
/// Ausserhalb der Schweiz oder ohne Antwort null; Ergebnisse bleiben eine Stunde je ~100 m im Zwischenspeicher.
/// </summary>
internal sealed class Ortsnamen(IHttpClientFactory fabrik, IMemoryCache cache) : IOrtsnamen
{
    public const string HttpClientName = "ortsnamen";

    public async Task<string?> OrtschaftAsync(double breite, double laenge, CancellationToken ct)
    {
        var schluessel = string.Create(CultureInfo.InvariantCulture, $"ort:{breite:0.000},{laenge:0.000}");
        if (cache.TryGetValue(schluessel, out string? bekannt))
        {
            return bekannt;
        }

        string? name = null;
        try
        {
            var url = string.Create(CultureInfo.InvariantCulture,
                $"https://api3.geo.admin.ch/rest/services/api/MapServer/identify?geometryType=esriGeometryPoint&sr=4326&tolerance=0&returnGeometry=false&lang=de&layers=all:ch.swisstopo-vd.ortschaftenverzeichnis_plz&geometry={laenge:0.000000},{breite:0.000000}");
            using var antwort = await fabrik.CreateClient(HttpClientName).GetAsync(url, ct);
            if (antwort.IsSuccessStatusCode)
            {
                using var json = await JsonDocument.ParseAsync(await antwort.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                name = Lesen(json.RootElement);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }

        cache.Set(schluessel, name, TimeSpan.FromHours(1));
        return name;
    }

    internal static string? Lesen(JsonElement r) =>
        r.TryGetProperty("results", out var liste) && liste.ValueKind == JsonValueKind.Array && liste.GetArrayLength() > 0
            && liste[0].TryGetProperty("attributes", out var a) && a.TryGetProperty("langtext", out var t)
            && t.ValueKind == JsonValueKind.String && t.GetString() is { Length: > 0 and <= 100 } n
            ? n
            : null;
}
