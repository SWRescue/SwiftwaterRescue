using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Mittel.Contracts;
using Swiftwater.Mittel.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Application;

/// <summary>Speicher des Moduls Mittel im Mandanten der Anfrage.</summary>
public interface IMittelSpeicher
{
    /// <summary>Einstellungen des Mandanten, beim ersten Zugriff mit Standardwerten angelegt.</summary>
    Task<Helikoptereinstellungen> EinstellungenAsync(CancellationToken ct);

    Task<EinsatzHelikopter?> SchalterAsync(Guid einsatzId, CancellationToken ct);

    void Hinzufuegen(EinsatzHelikopter schalter);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Stand einer Abfrage der ADS-B-Quellen.</summary>
public sealed record Adsbstand(IReadOnlyList<Luftfahrzeug> Luftfahrzeuge, DateTimeOffset? Abgerufen, bool Erreichbar);

/// <summary>Offene ADS-B-Daten über den Server, für alle Mandanten gemeinsam zwischengespeichert (HE-01, HE-04).</summary>
public interface IAdsbQuelle
{
    /// <summary>Luftfahrzeuge in den Kreisen; Antworten werden <paramref name="zwischenspeicherS"/> Sekunden gehalten.</summary>
    Task<Adsbstand> AbfragenAsync(IReadOnlyList<Kreis> kreise, IReadOnlyList<string> quellen, int zwischenspeicherS, CancellationToken ct);

    /// <summary>Gemerkte Positionen eines Luftfahrzeugs seit dem Zeitpunkt, älteste zuerst.</summary>
    IReadOnlyList<SpurpunktDto> Spur(string hex, DateTimeOffset seit);

    IReadOnlyList<AdsbQuellenstandDto> Stand();
}

public sealed record HelikopterAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record HelikopterUmgebungAbfrage;

public sealed record HelikopterSchaltenBefehl(Guid Akteur, Guid EinsatzId, bool An);

public sealed record HelikoptereinstellungenAbfrage;

public sealed record HelikoptereinstellungenAendernBefehl(HelikoptereinstellungenDto Daten);

public sealed record AdsbQuellenstandAbfrage;

/// <summary>
/// Helikopter auf der Karte aus offenen ADS-B-Daten (HE-01 bis HE-05): Abfrage über den Server nur in der
/// Relevanzzone des Einsatzes bzw. um die aktiven festen Standorte, gefiltert nach den Einstellungen.
/// </summary>
public sealed class Helikopter(
    IMittelSpeicher speicher,
    IAdsbQuelle quelle,
    IEinsatzZugriff einsaetze,
    IEinsatzorte orte,
    IAufzeichnungsspur aufzeichnung,
    TimeProvider zeit) :
    IHandler<HelikopterAbfrage, HelikopterDto>,
    IHandler<HelikopterUmgebungAbfrage, HelikopterDto>,
    IHandler<HelikopterSchaltenBefehl, Erledigt>,
    IHandler<HelikoptereinstellungenAbfrage, HelikoptereinstellungenDto>,
    IHandler<HelikoptereinstellungenAendernBefehl, Erledigt>,
    IHandler<AdsbQuellenstandAbfrage, IReadOnlyList<AdsbQuellenstandDto>>
{
    public async Task<Result<HelikopterDto>> Handle(HelikopterAbfrage anfrage, CancellationToken ct)
    {
        var z = await einsaetze.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler!;
        }

        var e = await speicher.EinstellungenAsync(ct);
        var schalter = await speicher.SchalterAsync(z.Wert.Id, ct);
        var an = e.An && (schalter?.An ?? e.StandardAn(z.Wert.EinsatztypId));
        var sichtbar = e.Sichtbar(z.Wert.Teilnehmend, z.Wert.Leitung);
        var schaltbar = e.An && z.Wert.Leitung && z.Wert.Laeuft;
        if (!an || !sichtbar || !z.Wert.Laeuft)
        {
            return new HelikopterDto(an, sichtbar, schaltbar, e.IntervallS, [], null, false);
        }

        var punkte = (await orte.LageorteAsync(z.Wert.Id, ct)).Select(o => (o.Breite, o.Laenge)).ToList();
        var kraefte = await einsaetze.EinsatzkraefteAsync(anfrage.Akteur, z.Wert.Id, ct);
        if (kraefte.IstErfolg)
        {
            punkte.AddRange(kraefte.Wert.Where(k => k is { Breite: not null, Laenge: not null }).Select(k => (k.Breite!.Value, k.Laenge!.Value)));
        }

        var (liste, abgerufen, erreichbar) = await AbfragenAsync(e, Zone.Kreise(punkte, e.UmkreisKm * 1000.0), ct);

        // AR-03: Helikopter aufzeichnen, solange die Aufzeichnung läuft (gedrosselt im Modul Einsätze)
        await aufzeichnung.LuftfahrzeugeAsync(z.Wert.Id, [.. liste.Where(l => l.Helikopter).Select(l => new LuftfahrzeugPosition(
            l.Hex, l.Rettung ?? l.Rufzeichen ?? l.Kennzeichen ?? l.Hex, l.Breite, l.Laenge, l.Gesehen))], ct);
        return new HelikopterDto(true, true, schaltbar, e.IntervallS, liste, abgerufen, erreichbar);
    }

    public async Task<Result<HelikopterDto>> Handle(HelikopterUmgebungAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        if (!e.An || e.HeimKm == 0)
        {
            return new HelikopterDto(false, true, false, e.IntervallS, [], null, false);
        }

        // HE-05: für alle Angemeldeten, ohne Einsatz
        var punkte = (await orte.FesteStandorteAsync(ct)).Select(o => (o.Breite, o.Laenge)).ToList();
        var (liste, abgerufen, erreichbar) = await AbfragenAsync(e, Zone.Kreise(punkte, e.HeimKm * 1000.0), ct);
        return new HelikopterDto(true, true, false, e.IntervallS, liste, abgerufen, erreichbar);
    }

    public async Task<Result<Erledigt>> Handle(HelikopterSchaltenBefehl befehl, CancellationToken ct)
    {
        var z = await einsaetze.LadenAsync(befehl.Akteur, befehl.EinsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler!;
        }

        if (!z.Wert.Leitung || !z.Wert.Laeuft)
        {
            return Fehler.Verboten("heli.leitung", "Nur die Einsatzleitung schaltet die Helikopter im laufenden Einsatz um.");
        }

        var e = await speicher.EinstellungenAsync(ct);
        if (!e.An)
        {
            return Fehler.Konflikt("heli.aus", "Die Helikopter-Anzeige ist in der Verwaltung ausgeschaltet.");
        }

        var schalter = await speicher.SchalterAsync(z.Wert.Id, ct);
        var bisher = schalter?.An ?? e.StandardAn(z.Wert.EinsatztypId);
        if (schalter is null)
        {
            speicher.Hinzufuegen(EinsatzHelikopter.Neu(z.Wert.Id, befehl.An));
        }
        else
        {
            schalter.An = befehl.An;
        }

        await speicher.SpeichernAsync(ct);
        if (bisher != befehl.An)
        {
            await einsaetze.LoggenAsync(z.Wert.Id, befehl.Akteur, befehl.An ? "heli_an" : "heli_aus", null, ct);
            await einsaetze.GeaendertAsync(z.Wert.Id, ct);
        }

        return Erledigt.Wert;
    }

    public async Task<Result<HelikoptereinstellungenDto>> Handle(HelikoptereinstellungenAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        return new HelikoptereinstellungenDto(
            e.An,
            e.Quellen,
            e.Filter,
            e.Sichtbarkeit,
            e.Oeffentlich,
            e.Replay,
            e.UmkreisKm,
            e.MaxHoeheM,
            e.MaxAlterS,
            e.SpurMin,
            e.IntervallS,
            e.HeimKm,
            [.. e.Rettungsliste.Select(r => new RettungskennungDto(r.Kennung, r.Name))],
            e.EinsatztypenAus,
            Helikoptereinstellungen.BekannteQuellen);
    }

    public async Task<Result<Erledigt>> Handle(HelikoptereinstellungenAendernBefehl befehl, CancellationToken ct)
    {
        var d = befehl.Daten;
        var e = await speicher.EinstellungenAsync(ct);
        var r = e.Aendern(new Helikopterwerte(
            d.An,
            d.Quellen,
            d.Filter ?? string.Empty,
            d.Sichtbarkeit ?? string.Empty,
            d.Oeffentlich,
            d.Replay,
            d.UmkreisKm,
            d.MaxHoeheM,
            d.MaxAlterS,
            d.SpurMin,
            d.IntervallS,
            d.HeimKm,
            [.. (d.Rettungsliste ?? []).Select(x => new Rettungskennung(x.Kennung ?? string.Empty, x.Name ?? string.Empty))],
            d.EinsatztypenAus));
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public Task<Result<IReadOnlyList<AdsbQuellenstandDto>>> Handle(AdsbQuellenstandAbfrage anfrage, CancellationToken ct) =>
        Task.FromResult<Result<IReadOnlyList<AdsbQuellenstandDto>>>(Result.Erfolg(quelle.Stand()));

    private async Task<(IReadOnlyList<LuftfahrzeugDto> Liste, DateTimeOffset? Abgerufen, bool Erreichbar)> AbfragenAsync(
        Helikoptereinstellungen e, IReadOnlyList<Kreis> kreise, CancellationToken ct)
    {
        if (kreise.Count == 0)
        {
            return ([], null, false);
        }

        var stand = await quelle.AbfragenAsync(kreise, e.Quellen, e.IntervallS, ct);
        var jetzt = zeit.GetUtcNow();
        var seit = jetzt.AddMinutes(-e.SpurMin);
        var liste = stand.Luftfahrzeuge
            .Where(lf => e.Zeigen(lf, jetzt) && Zone.Enthaelt(kreise, lf.Breite, lf.Laenge))
            .OrderBy(lf => lf.Hex, StringComparer.Ordinal)
            .Select(lf =>
            {
                var rettung = e.Rettung(lf);
                return new LuftfahrzeugDto(
                    lf.Hex,
                    lf.Rufzeichen,
                    lf.Kennzeichen,
                    lf.Typ,
                    lf.Beschreibung,
                    rettung,
                    lf.IstHelikopter || rettung is not null,
                    lf.Breite,
                    lf.Laenge,
                    lf.HoeheM,
                    lf.AmBoden,
                    lf.GeschwindigkeitMs,
                    lf.Kurs,
                    lf.SteigrateMs,
                    lf.Gesehen,
                    e.SpurMin == 0 ? [] : quelle.Spur(lf.Hex, seit));
            })
            .ToList();
        return (liste, stand.Abgerufen, stand.Erreichbar);
    }
}

public static class MittelApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddMittelApplication(this IServiceCollection services)
    {
        services.AddScoped<Helikopter>();
        services.AddScoped<Fahrzeuge>();
        services.AddScoped<IDatenquellen, MittelDatenquellen>();
        foreach (var schnittstelle in typeof(Helikopter).GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IHandler<,>)))
        {
            services.AddScoped(schnittstelle, sp => sp.GetRequiredService<Helikopter>());
        }

        foreach (var schnittstelle in typeof(Fahrzeuge).GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IHandler<,>)))
        {
            services.AddScoped(schnittstelle, sp => sp.GetRequiredService<Fahrzeuge>());
        }

        return services;
    }
}
