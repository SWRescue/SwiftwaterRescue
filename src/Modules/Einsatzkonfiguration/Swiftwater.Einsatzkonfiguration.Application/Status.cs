using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Einsatzkonfiguration.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Application;

/// <summary>Statusmeldungen und Eintreffzeit einstellen (ST-02 bis ST-05, ST-09), Recht «Einsatz einstellen».</summary>
public sealed record StatusvorgabenAbfrage;

public sealed class StatusvorgabenAbfrageHandler(IKonfigurationSpeicher speicher) : IHandler<StatusvorgabenAbfrage, StatusvorgabenDto>
{
    public async Task<Result<StatusvorgabenDto>> Handle(StatusvorgabenAbfrage anfrage, CancellationToken ct)
    {
        var einstellungen = await speicher.EinstellungenAsync(ct);
        await speicher.SpeichernAsync(ct);
        return einstellungen.Status.AlsDto();
    }
}

public sealed record StatusvorgabenSpeichernBefehl(Guid Akteur, StatusvorgabenDto Daten);

public sealed class StatusvorgabenSpeichernHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<StatusvorgabenSpeichernBefehl, StatusvorgabenDto>
{
    public async Task<Result<StatusvorgabenDto>> Handle(StatusvorgabenSpeichernBefehl anfrage, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(anfrage.Daten);
        var einstellungen = await speicher.EinstellungenAsync(ct);
        var typen = (await speicher.EinsatztypenAsync(ct)).Where(t => !t.Geloescht).Select(t => t.Id).ToList();
        var optionen = (await speicher.EinrueckoptionenAsync(ct)).Select(o => o.Code).ToList();
        var geprueft = Statusvorgaben.Pruefen(anfrage.Daten.AlsDomain(), typen, optionen);
        if (!geprueft.IstErfolg)
        {
            return geprueft.Fehler!;
        }

        einstellungen.StatusSetzen(geprueft.Wert);
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "status", "Statusmeldungen eingestellt", anfrage.Akteur, ct);
        return geprueft.Wert.AlsDto();
    }
}

/// <summary>Verbindungstest des Routingdienstes mit einer Beispielfahrt Bern → Thun (ST-05).</summary>
public sealed record RoutingTestBefehl(Guid Akteur, RoutingTestAnfrage Daten);

public sealed class RoutingTestHandler(IRoutingdienst routing, IApplikationslog log) : IHandler<RoutingTestBefehl, RoutingErgebnisDto>
{
    public async Task<Result<RoutingErgebnisDto>> Handle(RoutingTestBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var art = d.Art?.Trim().ToLowerInvariant() ?? string.Empty;
        var url = d.Url?.Trim().TrimEnd('/') ?? string.Empty;
        if (!Statusvorgaben.Routingarten.Contains(art) || !Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http"))
        {
            return Fehler.Validierung("status.routing_ungueltig", "Routingdienst: OSRM oder Valhalla mit einer http(s)-Adresse.");
        }

        var ergebnis = await routing.FahrtAsync(art, url, 46.9480, 7.4474, 46.7580, 7.6280, ct);
        // Ohne Adresse und ohne Standorte im Log
        await log.SchreibenAsync(ergebnis.Ok ? Logstufe.Info : Logstufe.Warnung, "status", $"Routingdienst getestet ({art}): {(ergebnis.Ok ? "ok" : "Fehler")}", anfrage.Akteur, ct);
        return ergebnis;
    }
}

internal static class StatusAbbildung
{
    public static StatusvorgabenDto AlsDto(this Statusvorgaben s) => new(
        [.. s.Liste.Select(a => new StatusartDto(a.Code, a.Name, a.Farbe, a.Verfuegbar, a.Aktiv, a.System))],
        s.Umwegfaktor,
        s.RueckfallKmh,
        s.RoutingArt,
        s.RoutingUrl,
        s.Typen.ToDictionary(t => t.Key, t => new StatustypDto(t.Value.Aus, t.Value.RadiusPls, t.Value.RadiusPosten, t.Value.RadiusStandort, t.Value.RadiusMarkierung, t.Value.Warnung)),
        s.Ziele.ToDictionary(z => z.Key, z => new StatuszielDto(z.Value.Zielart, z.Value.StandortId, z.Value.Folgezielart, z.Value.FolgeStandortId, z.Value.Anfangsstatus)));

    public static Statusvorgaben AlsDomain(this StatusvorgabenDto d) => new(
        [.. (d.Liste ?? []).Select(a => new Statusart(a.Code, a.Name, a.Farbe, a.Verfuegbar, a.Aktiv, a.System))],
        d.Umwegfaktor,
        d.RueckfallKmh,
        d.RoutingArt,
        d.RoutingUrl,
        (d.Typen ?? new Dictionary<Guid, StatustypDto>()).ToDictionary(t => t.Key, t => new Statustyp(t.Value.Aus ?? [], t.Value.RadiusPls, t.Value.RadiusPosten, t.Value.RadiusStandort, t.Value.RadiusMarkierung, t.Value.Warnung)),
        (d.Ziele ?? new Dictionary<string, StatuszielDto>()).ToDictionary(z => z.Key, z => new Statusziel(z.Value.Zielart, z.Value.StandortId, z.Value.Folgezielart, z.Value.FolgeStandortId, z.Value.Anfangsstatus)));
}
