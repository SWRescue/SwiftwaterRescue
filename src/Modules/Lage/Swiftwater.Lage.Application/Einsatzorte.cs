using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Application;

/// <summary>PLS des Einsatzes und der Rettlinge für andere Module.</summary>
internal sealed class Einsatzorte(ILageSpeicher speicher, IEinsatzZugriff einsaetze, TimeProvider zeit) : IEinsatzorte
{
    public async Task<IReadOnlyList<OrtDto>> PlsAsync(Guid einsatzId, CancellationToken ct)
    {
        if (await speicher.LageAsync(einsatzId, ct) is not { } lage)
        {
            return [];
        }

        var orte = new List<OrtDto>();
        if (lage is { PlsBreite: { } b, PlsLaenge: { } l })
        {
            orte.Add(new OrtDto(b, l));
        }

        orte.AddRange(lage.Rettlinge.Select(r => new OrtDto(r.Breite, r.Laenge)));
        return orte;
    }

    public async Task<IReadOnlyList<OrtDto>> LageorteAsync(Guid einsatzId, CancellationToken ct)
    {
        var orte = (await PlsAsync(einsatzId, ct)).ToList();
        foreach (var m in await speicher.MarkierungenAsync(einsatzId, ct))
        {
            orte.AddRange(m.Punkte.Select(p => new OrtDto(p.Breite, p.Laenge)));
        }

        return orte;
    }

    public async Task<IReadOnlyList<OrtDto>> FesteStandorteAsync(CancellationToken ct) =>
        [.. (await speicher.StandorteAsync(ct)).Where(s => s.Aktiv).Select(s => new OrtDto(s.Breite, s.Laenge))];

    public async Task<IReadOnlyList<BenannterOrtDto>> SchwallbetriebeAsync(CancellationToken ct)
    {
        var schwall = (await speicher.EigenschaftenAsync(ct)).Where(e => e.Aktiv && e.Wirkung == Wirkung.Schwall).Select(e => e.Id).ToHashSet();
        if (schwall.Count == 0)
        {
            return [];
        }

        return [.. (await speicher.StandorteAsync(ct))
            .Where(s => s.Aktiv && s.Eigenschaften.Any(schwall.Contains))
            .Select(s => new BenannterOrtDto(s.Id, s.Name, s.Breite, s.Laenge))];
    }

    public async Task<Result> SystemPlsAsync(Guid einsatzId, DateTimeOffset alarmzeit, double breite, double laenge, CancellationToken ct)
    {
        var lage = await speicher.LageAsync(einsatzId, ct);
        if (lage is null)
        {
            lage = Einsatzlage.Neu(einsatzId);
            speicher.Hinzufuegen(lage);
        }

        var r = lage.PlsSetzen(breite, laenge, null, alarmzeit, zeit.GetUtcNow());
        if (!r.IstErfolg)
        {
            return r;
        }

        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(einsatzId, null, "pls", new Dictionary<string, string>
        {
            ["breite"] = Abbildung.Zahl(breite),
            ["laenge"] = Abbildung.Zahl(laenge),
            ["zeit"] = Abbildung.Zeit(alarmzeit),
        }, ct);
        await einsaetze.GeaendertAsync(einsatzId, ct);
        return Result.Erfolg();
    }

    public async Task<Result> UebungsPlsAsync(Guid einsatzId, Guid? rettlingId, int? rettlingNummer, double breite, double laenge, DateTimeOffset plsZeit, Guid? akteur, CancellationToken ct)
    {
        var lage = await speicher.LageAsync(einsatzId, ct);
        var neu = lage is null || (rettlingId is null && lage.PlsBreite is null);
        if (lage is null)
        {
            lage = Einsatzlage.Neu(einsatzId);
            speicher.Hinzufuegen(lage);
        }

        var jetzt = zeit.GetUtcNow();
        var zeitpunkt = plsZeit > jetzt ? jetzt : plsZeit;
        var r = rettlingId is { } rid
            ? lage.RettlingPlsSetzen(rid, breite, laenge, zeitpunkt, zeitpunkt, jetzt)
            : lage.PlsSetzen(breite, laenge, zeitpunkt, DateTimeOffset.MinValue, jetzt);
        if (!r.IstErfolg)
        {
            return r;
        }

        await speicher.SpeichernAsync(ct);
        var daten = new Dictionary<string, string>
        {
            ["breite"] = Abbildung.Zahl(Geometrie.Runden(breite)),
            ["laenge"] = Abbildung.Zahl(Geometrie.Runden(laenge)),
            ["zeit"] = Abbildung.Zeit(zeitpunkt),
        };
        if (rettlingNummer is { } n)
        {
            daten["nummer"] = n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        await einsaetze.LoggenAsync(einsatzId, akteur, rettlingId is not null ? "rettling_pls" : neu ? "pls" : "pls_geaendert", daten, ct);
        await einsaetze.GeaendertAsync(einsatzId, ct);
        return Result.Erfolg();
    }
}
