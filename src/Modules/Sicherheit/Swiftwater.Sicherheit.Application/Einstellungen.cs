using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Sicherheit.Contracts;
using Swiftwater.Sicherheit.Domain;

namespace Swiftwater.Sicherheit.Application;

public sealed record SicherheitseinstellungenAbfrage;

public sealed record SicherheitseinstellungenAendernBefehl(SicherheitseinstellungenDto Daten);

public sealed record PersoenlicherKaelteschutzAbfrage(Guid Akteur);

public sealed record PersoenlicherKaelteschutzBefehl(Guid Akteur, string? Kaelteschutz);

/// <summary>Einstellungen der Sicherheit (SO-06, WZT-03, TM-07) und persönlicher Kälteschutz (WZT-02). Rechte prüfen die Endpunkte.</summary>
public sealed class SicherheitEinstellungen(ISicherheitsSpeicher speicher) :
    IHandler<SicherheitseinstellungenAbfrage, SicherheitseinstellungenDto>,
    IHandler<SicherheitseinstellungenAendernBefehl, Erledigt>,
    IHandler<PersoenlicherKaelteschutzAbfrage, PersoenlicherKaelteschutzDto>,
    IHandler<PersoenlicherKaelteschutzBefehl, Erledigt>
{
    public async Task<Result<SicherheitseinstellungenDto>> Handle(SicherheitseinstellungenAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var n = e.Notruf;
        var w = e.Wasserzeit;
        var t = e.Totmann;
        return new SicherheitseinstellungenDto(
            new NotrufeinstellungenDto(n.Empfaenger, n.UmkreisKm, n.HaltenS, n.CountdownS, n.Bestaetigen),
            new WasserzeiteinstellungenDto(w.Baender, w.Minuten, w.Aus, w.Standard, w.VorwarnungProzent, w.Stufe, w.Automatisch, w.AutomatischS, w.StoppS, w.AbstandM, w.UmkreisKm),
            new TotmanneinstellungenDto(t.Rollen, t.Optionen, t.Wasser, t.StillMin, t.StillM, t.AntwortS, t.NotrufS, t.Verloren, t.VerlorenMin, t.VerlorenStufe, t.Bewegung));
    }

    public async Task<Result<Erledigt>> Handle(SicherheitseinstellungenAendernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var e = await speicher.EinstellungenAsync(ct);
        var r = e.Aendern(
            new Notrufvorgaben(d.Notruf.Empfaenger, d.Notruf.UmkreisKm, d.Notruf.HaltenS, d.Notruf.CountdownS, d.Notruf.Bestaetigen),
            new Wasserzeitvorgaben(
                d.Wasserzeit.Baender, d.Wasserzeit.Minuten, d.Wasserzeit.Aus, d.Wasserzeit.Standard, d.Wasserzeit.VorwarnungProzent, d.Wasserzeit.Stufe,
                d.Wasserzeit.Automatisch, d.Wasserzeit.AutomatischS, d.Wasserzeit.StoppS, d.Wasserzeit.AbstandM, d.Wasserzeit.UmkreisKm),
            new Totmannvorgaben(
                d.Totmann.Rollen, d.Totmann.Optionen, d.Totmann.Wasser, d.Totmann.StillMin, d.Totmann.StillM, d.Totmann.AntwortS, d.Totmann.NotrufS,
                d.Totmann.Verloren, d.Totmann.VerlorenMin, d.Totmann.VerlorenStufe, d.Totmann.Bewegung));
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<PersoenlicherKaelteschutzDto>> Handle(PersoenlicherKaelteschutzAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var p = await speicher.KaelteschutzAsync(anfrage.Akteur, ct);
        return new PersoenlicherKaelteschutzDto(p?.Vorgabe, e.Wasserzeit.Angeboten);
    }

    public async Task<Result<Erledigt>> Handle(PersoenlicherKaelteschutzBefehl anfrage, CancellationToken ct)
    {
        var p = await speicher.KaelteschutzAsync(anfrage.Akteur, ct);
        if (p is null)
        {
            p = Kaelteschutzvorgabe.Neu(anfrage.Akteur);
            speicher.Hinzufuegen(p);
        }

        var r = p.VorgabeSetzen(string.IsNullOrEmpty(anfrage.Kaelteschutz) ? null : anfrage.Kaelteschutz);
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>Teilnahme oder Einsatz beendet: Notrufe, Wasserzeiten und Totmann-Meldungen der Person bzw. aller beenden (SO-04, WZT-09).</summary>
internal sealed class SicherheitTeilnahmeEnde(ISicherheitsSpeicher speicher, TimeProvider zeit) : ITeilnahmeBeendet
{
    public async Task BeendetAsync(Guid einsatzId, Guid? kontoId, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        bool Betroffen(Guid k) => kontoId is null || kontoId == k;
        foreach (var n in (await speicher.NotrufeAsync(einsatzId, true, ct)).Where(n => Betroffen(n.KontoId)))
        {
            n.Beenden(null, jetzt);
        }

        foreach (var w in (await speicher.WasserzeitenAsync(einsatzId, true, ct)).Where(w => Betroffen(w.KontoId)))
        {
            w.Beenden(null, jetzt);
        }

        foreach (var t in (await speicher.TotmannAsync(einsatzId, true, ct)).Where(t => Betroffen(t.KontoId)))
        {
            t.Beenden(null, Totmannende.Austritt, jetzt);
        }

        foreach (var z in (await speicher.ZustaendeAsync(einsatzId, ct)).Where(z => Betroffen(z.KontoId)))
        {
            z.Ueberwachung(false, jetzt);
            z.WasserZuruecksetzen();
        }

        await speicher.SpeichernAsync(ct);
    }
}

/// <summary>Konto gelöscht: Daten der Person in der Sicherheit entfernen (TM-09).</summary>
internal sealed class SicherheitPersonEntfernt(ISicherheitsSpeicher speicher) : IPersonEntfernt
{
    public Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct) =>
        kontoGeloescht ? speicher.PersonLoeschenAsync(kontoId, ct) : Task.CompletedTask;
}

public static class SicherheitApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddSicherheitApplication(this IServiceCollection services)
    {
        Handler<SicherheitImEinsatz>(services);
        Handler<SicherheitEinstellungen>(services);
        services.AddScoped<IStandortEmpfaenger>(sp => sp.GetRequiredService<SicherheitImEinsatz>());
        services.AddScoped<IStatusEmpfaenger>(sp => sp.GetRequiredService<SicherheitImEinsatz>());
        services.AddScoped<ITeilnahmeBeendet, SicherheitTeilnahmeEnde>();
        services.AddScoped<IPersonEntfernt, SicherheitPersonEntfernt>();
        services.AddScoped<IReviewquelle, WasserzeitReviewquelle>();
        services.AddScoped<IWasserzeitsummen, Wasserzeitsummen>();
        return services;
    }

    private static void Handler<T>(IServiceCollection services)
        where T : class
    {
        services.AddScoped<T>();
        foreach (var schnittstelle in typeof(T).GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IHandler<,>)))
        {
            services.AddScoped(schnittstelle, sp => sp.GetRequiredService<T>());
        }
    }
}
