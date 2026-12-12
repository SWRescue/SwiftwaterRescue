using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Organisation.Domain.Einstellungen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Einstellungen;

/// <summary>Einstellungen der Organisation; lesen darf jedes Mitglied (Vorgaben für Sprache und Einheiten).</summary>
public sealed record EinstellungenAbfrage;

public sealed class EinstellungenAbfrageHandler(IOrganisationSpeicher speicher) : IHandler<EinstellungenAbfrage, EinstellungenDto>
{
    public async Task<Result<EinstellungenDto>> Handle(EinstellungenAbfrage anfrage, CancellationToken ct) =>
        EinstellungenText.AlsDto(await speicher.EinstellungenAsync(ct));
}

/// <summary>Vorgaben der Organisation für andere Module (KO-09).</summary>
public sealed class Organisationsvorgaben(IOrganisationSpeicher speicher) : IOrganisationsvorgaben
{
    public async Task<string> GeschwindigkeitAsync(CancellationToken ct) =>
        EinstellungenText.Text((await speicher.EinstellungenAsync(ct)).Geschwindigkeit);
}

/// <summary>Einstellungen speichern (ML-03, KO-09, VW-07).</summary>
public sealed record EinstellungenSpeichernBefehl(Guid Akteur, EinstellungenDto Daten);

public sealed class EinstellungenSpeichernHandler(IOrganisationSpeicher speicher, IApplikationslog log) : IHandler<EinstellungenSpeichernBefehl, EinstellungenDto>
{
    public async Task<Result<EinstellungenDto>> Handle(EinstellungenSpeichernBefehl anfrage, CancellationToken ct)
    {
        if (EinstellungenText.Einheit(anfrage.Daten.Geschwindigkeit) is not { } einheit)
        {
            return Fehler.Validierung("einstellungen.einheit_ungueltig", "Einheit «ms», «kmh» oder «beide».");
        }

        var einstellungen = await speicher.EinstellungenAsync(ct);
        var geaendert = einstellungen.Aendern(anfrage.Daten.Vorgabesprache, einheit, anfrage.Daten.ApplogFristTage);
        if (!geaendert.IstErfolg)
        {
            return geaendert.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "einstellungen", "Sprache und Einheiten geändert", anfrage.Akteur, ct);
        return EinstellungenText.AlsDto(einstellungen);
    }
}

public static class EinstellungenText
{
    public static EinstellungenDto AlsDto(Organisationseinstellungen e) => new(e.Vorgabesprache, Text(e.Geschwindigkeit), e.ApplogFristTage);

    public static string Text(Geschwindigkeitseinheit einheit) => einheit switch
    {
        Geschwindigkeitseinheit.KilometerProStunde => "kmh",
        Geschwindigkeitseinheit.Beide => "beide",
        _ => "ms",
    };

    public static Geschwindigkeitseinheit? Einheit(string? text) => text switch
    {
        "ms" => Geschwindigkeitseinheit.MeterProSekunde,
        "kmh" => Geschwindigkeitseinheit.KilometerProStunde,
        "beide" => Geschwindigkeitseinheit.Beide,
        _ => null,
    };
}

/// <summary>Applikationslog lesen (VW-06), neuste zuerst, seitenweise.</summary>
public sealed record ApplogAbfrage(long? Vor, string? Stufe, string? Suche);

public sealed class ApplogAbfrageHandler(IApplogSpeicher speicher, IMitgliederVerzeichnis verzeichnis) : IHandler<ApplogAbfrage, ApplogDto>
{
    public const int Seite = 200;

    public async Task<Result<ApplogDto>> Handle(ApplogAbfrage anfrage, CancellationToken ct)
    {
        Logstufe? stufe = anfrage.Stufe switch
        {
            "info" => Logstufe.Info,
            "warnung" => Logstufe.Warnung,
            "fehler" => Logstufe.Fehler,
            _ => null,
        };
        var suche = string.IsNullOrWhiteSpace(anfrage.Suche) ? null : anfrage.Suche.Trim();
        var eintraege = await speicher.SeiteAsync(anfrage.Vor, Seite + 1, stufe, suche, ct);
        var namen = (await verzeichnis.ImMandantAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
        return new ApplogDto(
            [
                .. eintraege.Take(Seite).Select(e => new LogeintragDto(
                    e.Id,
                    e.Zeit,
                    e.Stufe switch { Logstufe.Warnung => "warnung", Logstufe.Fehler => "fehler", _ => "info" },
                    e.Bereich,
                    e.Text,
                    e.KontoId,
                    e.KontoId is { } k && namen.TryGetValue(k, out var name) ? name : null)),
            ],
            eintraege.Count > Seite);
    }
}
