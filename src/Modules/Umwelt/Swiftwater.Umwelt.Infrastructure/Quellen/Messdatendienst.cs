using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Contracts;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Infrastructure.Quellen;

/// <summary>Konfiguration «Umwelt»: Quellen der Messdaten und Zwischenspeicher (für den ganzen Server).</summary>
public sealed class UmweltKonfiguration
{
    public const string Abschnitt = "Umwelt";

    /// <summary>Schnittstelle api.existenz.ch (Vorrang).</summary>
    public bool Schnittstelle { get; set; } = true;

    /// <summary>Daten der Karte auf hydrodaten.admin.ch (Gefahrenstufe, Einordnung, Ersatz).</summary>
    public bool Webseite { get; set; } = true;

    /// <summary>Messwerte zwischenspeichern in Sekunden (das BAFU misst alle 10 Minuten).</summary>
    public int ZwischenspeicherS { get; set; } = 300;

    /// <summary>Unwetterwarnungen von MeteoSchweiz über MeteoAlarm abrufen (UW-03).</summary>
    public bool Unwetter { get; set; } = true;

    /// <summary>Feed von MeteoAlarm für die Schweiz.</summary>
    public string UnwetterAdresse { get; set; } = "https://feeds.meteoalarm.org/api/v1/warnings/feeds-switzerland";
}

/// <summary>Eine Quelle der Messdaten.</summary>
internal interface IHydroquelle
{
    string Name { get; }

    bool Eingeschaltet(UmweltKonfiguration k);

    /// <summary>Stationen und Werte; leer, wenn die Quelle nicht (gültig) antwortet.</summary>
    Task<(Dictionary<string, Station> Stationen, Dictionary<string, Messwerte> Werte)?> AbrufenAsync(CancellationToken ct);
}

/// <summary>
/// Hält die Messdaten aller Stationen für den ganzen Server zwischen (PA-03): ein Abruf aller Quellen je Ablauf des Zwischenspeichers,
/// Werte der vorrangigen Quelle gehen vor, die übrigen ergänzen. Nach einem Fehlschlag eine Minute Pause, die bisherigen Daten bleiben.
/// </summary>
internal sealed class Messdatendienst(
    IEnumerable<IHydroquelle> quellen,
    IOptions<UmweltKonfiguration> konfiguration,
    TimeProvider zeit,
    ILogger<Messdatendienst> log) : IMessdatenQuelle, IDisposable
{
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(1);
    private readonly SemaphoreSlim _sperre = new(1, 1);
    private readonly Dictionary<string, QuellenstandDto> _stand = [];
    private Messdaten _daten = Messdaten.Keine;
    private DateTimeOffset? _fehlschlag;

    public async Task<Messdaten> AktuellAsync(CancellationToken ct)
    {
        if (Frisch())
        {
            return _daten;
        }

        await _sperre.WaitAsync(ct);
        try
        {
            if (!Frisch())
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

    public IReadOnlyList<QuellenstandDto> Stand()
    {
        var k = konfiguration.Value;
        lock (_stand)
        {
            return [.. quellen.Select(q => _stand.TryGetValue(q.Name, out var s) ? s with { Eingeschaltet = q.Eingeschaltet(k) }
                : new QuellenstandDto(q.Name, q.Eingeschaltet(k), false, null, null, 0, 0, 0, null))];
        }
    }

    public void Dispose() => _sperre.Dispose();

    private bool Frisch()
    {
        var jetzt = zeit.GetUtcNow();
        var ttl = TimeSpan.FromSeconds(Math.Clamp(konfiguration.Value.ZwischenspeicherS, 60, 3600));
        return (_daten.Abgerufen is { } a && jetzt - a < ttl) || (_fehlschlag is { } f && jetzt - f < Pause);
    }

    private async Task AbrufenAsync(CancellationToken ct)
    {
        var k = konfiguration.Value;
        var stationen = new Dictionary<string, Station>();
        var werte = new Dictionary<string, Messwerte>();
        var ok = false;
        foreach (var q in quellen.Where(q => q.Eingeschaltet(k)))
        {
            var start = zeit.GetTimestamp();
            string? fehler = null;
            (Dictionary<string, Station> Stationen, Dictionary<string, Messwerte> Werte)? r = null;
            try
            {
                r = await q.AbrufenAsync(ct);
                fehler = r is null ? "keine gültige Antwort" : null;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException)
            {
                fehler = e.GetType().Name;
            }

            var ms = (int)zeit.GetElapsedTime(start).TotalMilliseconds;
            Festhalten(q.Name, r, ms, fehler);
            if (r is not { } d)
            {
                log.LogWarning("Messdaten: Quelle {Quelle} ohne Antwort ({Fehler})", q.Name, fehler);
                continue;
            }

            ok = true;
            foreach (var (id, s) in d.Stationen)
            {
                stationen.TryAdd(id, s);
            }

            foreach (var (id, w) in d.Werte)
            {
                werte[id] = werte.TryGetValue(id, out var bisher) ? bisher.Ergaenzen(w) : w;
            }
        }

        if (ok && stationen.Count > 0)
        {
            _daten = new Messdaten(stationen, werte, zeit.GetUtcNow(), true);
            _fehlschlag = null;
        }
        else
        {
            _daten = _daten with { Erreichbar = false };
            _fehlschlag = zeit.GetUtcNow();
        }
    }

    private void Festhalten(string name, (Dictionary<string, Station> Stationen, Dictionary<string, Messwerte> Werte)? r, int ms, string? fehler)
    {
        var jetzt = zeit.GetUtcNow();
        lock (_stand)
        {
            _stand.TryGetValue(name, out var alt);
            _stand[name] = new QuellenstandDto(name, true, r is not null, jetzt, r is not null ? jetzt : alt?.Erfolgreich,
                r?.Stationen.Count ?? 0, r?.Werte.Count ?? 0, ms, fehler);
        }
    }
}
