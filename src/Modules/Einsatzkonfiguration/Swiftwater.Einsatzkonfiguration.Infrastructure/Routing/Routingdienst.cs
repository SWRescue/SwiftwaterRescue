using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Swiftwater.Einsatzkonfiguration.Contracts;

namespace Swiftwater.Einsatzkonfiguration.Infrastructure.Routing;

/// <summary>Einstellungen des Moduls aus der Konfiguration (Abschnitt «Einsatzkonfiguration»).</summary>
public sealed class EinsatzkonfigurationKonfiguration
{
    public const string Abschnitt = "Einsatzkonfiguration";

    /// <summary>Routingdienst im internen Netz erlauben (z. B. eigener OSRM-Server).</summary>
    public bool InterneAdressenErlaubt { get; set; }
}

/// <summary>Fahrzeit über OSRM (<c>/route/v1/driving</c>) oder Valhalla (<c>/route</c>), mit kurzem Timeout (ST-05).</summary>
internal sealed class Routingdienst(IHttpClientFactory fabrik) : IRoutingdienst
{
    public const string HttpClientName = "routing";

    public async Task<RoutingErgebnisDto> FahrtAsync(string art, string url, double vonBreite, double vonLaenge, double nachBreite, double nachLaenge, CancellationToken ct)
    {
        var uhr = Stopwatch.StartNew();
        var client = fabrik.CreateClient(HttpClientName);
        try
        {
            using var antwort = art == "valhalla"
                ? await client.PostAsJsonAsync(url + "/route", new
                {
                    locations = new[] { new { lat = vonBreite, lon = vonLaenge }, new { lat = nachBreite, lon = nachLaenge } },
                    costing = "auto",
                    directions_options = new { units = "kilometers" },
                }, ct)
                : await client.GetAsync(string.Create(CultureInfo.InvariantCulture, $"{url}/route/v1/driving/{vonLaenge},{vonBreite};{nachLaenge},{nachBreite}?overview=false"), ct);
            var http = (int)antwort.StatusCode;
            if (!antwort.IsSuccessStatusCode)
            {
                return new(false, null, null, uhr.ElapsedMilliseconds, http, "HTTP " + http);
            }

            using var json = await JsonDocument.ParseAsync(await antwort.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var (sekunden, meter) = art == "valhalla" ? Valhalla(json.RootElement) : Osrm(json.RootElement);
            return sekunden is null
                ? new(false, null, null, uhr.ElapsedMilliseconds, http, "Keine Route")
                : new(true, Math.Round(sekunden.Value), meter is null ? null : Math.Round(meter.Value), uhr.ElapsedMilliseconds, http, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            return new(false, null, null, uhr.ElapsedMilliseconds, null, ex is TaskCanceledException ? "Zeitüberschreitung" : "Keine Verbindung");
        }
    }

    private static (double?, double?) Osrm(JsonElement r) =>
        r.TryGetProperty("routes", out var routes) && routes.ValueKind == JsonValueKind.Array && routes.GetArrayLength() > 0
            && routes[0].TryGetProperty("duration", out var d) && d.TryGetDouble(out var s)
            ? (s, routes[0].TryGetProperty("distance", out var m) && m.TryGetDouble(out var mm) ? mm : null)
            : (null, null);

    private static (double?, double?) Valhalla(JsonElement r) =>
        r.TryGetProperty("trip", out var trip) && trip.TryGetProperty("summary", out var sum)
            && sum.TryGetProperty("time", out var t) && t.TryGetDouble(out var s)
            ? (s, sum.TryGetProperty("length", out var l) && l.TryGetDouble(out var km) ? km * 1000 : null)
            : (null, null);
}
