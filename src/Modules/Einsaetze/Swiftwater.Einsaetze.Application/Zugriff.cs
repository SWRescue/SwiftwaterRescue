using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Zugriff des Moduls Lage auf Einsätze nach den Regeln des Einsatz-Kerns.</summary>
internal sealed class EinsatzZugriff(EinsatzDienst dienst) : IEinsatzZugriff
{
    public async Task<Result<EinsatzZugriffDto>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var k = geladen.Wert;
        var rettlinge = (await dienst.Speicher.RettlingeAsync(einsatzId, ct))
            .Where(r => !r.Entfernt)
            .Select(r => new RettlingKurzDto(r.Id, r.Nummer, r.Stand))
            .ToList();
        return new EinsatzZugriffDto(k.Einsatz.Id, k.Einsatz.EinsatztypId, k.Einsatz.Alarmzeit, k.Einsatz.Laeuft, k.Leitung, k.Teilnehmend, k.Funktionen, rettlinge);
    }

    public async Task<Result<EinsatzZugriffDto>> OeffentlichAsync(string token, CancellationToken ct)
    {
        if (await dienst.OeffentlichLadenAsync(token, ct) is not (_, { Einsatz.Laeuft: true } k))
        {
            return OeffentlichHandler.Ungueltig;
        }

        var rettlinge = (await dienst.Speicher.RettlingeAsync(k.Einsatz.Id, ct))
            .Where(r => !r.Entfernt)
            .Select(r => new RettlingKurzDto(r.Id, r.Nummer, r.Stand))
            .ToList();
        return new EinsatzZugriffDto(k.Einsatz.Id, k.Einsatz.EinsatztypId, k.Einsatz.Alarmzeit, true, false, false, k.Funktionen, rettlinge);
    }

    public async Task LoggenAsync(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten, CancellationToken ct)
    {
        dienst.Loggen(einsatzId, kontoId, art, daten);
        await dienst.Speicher.SpeichernAsync(ct);
    }

    public Task GeaendertAsync(Guid einsatzId, CancellationToken ct) => dienst.Meldungen.GeaendertAsync(einsatzId, ct);

    public async Task<Result<IReadOnlyList<EinsatzkraftStandDto>>> EinsatzkraefteAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var k = geladen.Wert;
        var namen = (await dienst.MitgliederAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
        IReadOnlyList<EinsatzkraftStandDto> liste = [.. k.Aktive.Select(t => new EinsatzkraftStandDto(
            t.KontoId,
            namen.GetValueOrDefault(t.KontoId, "?"),
            k.IstLeitung(t.KontoId),
            t.EinrueckoptionId,
            t.SpezialrolleId,
            k.Konfig.Einrueckoptionen.FirstOrDefault(o => o.Id == t.EinrueckoptionId)?.StandortTeilen == true,
            t.Breite,
            t.Laenge,
            t.StandortZeit,
            t.StandortManuell))];
        return Result<IReadOnlyList<EinsatzkraftStandDto>>.Erfolg(liste);
    }

    public async Task MeldenAsync(IReadOnlyCollection<Guid> konten, Guid einsatzId, string art, string stufe, string titel, string text, CancellationToken ct)
    {
        var einsatz = await dienst.Speicher.EinsatzAsync(einsatzId, ct);
        await dienst.MeldenAsync(konten, new MeldungDto(art, string.Empty, einsatzId, stufe, titel, text, einsatz?.Typfarbe, null), ct);
    }
}

/// <summary>Frühere Teilnahmen für andere Module (z. B. Checklisten nach dem Einsatzende).</summary>
internal sealed class TeilnahmeVerlauf(EinsatzDienst dienst) : ITeilnahmeVerlauf
{
    public async Task<IReadOnlyList<BeendeteTeilnahmeDto>> BeendeteAsync(Guid kontoId, DateTimeOffset seit, CancellationToken ct)
    {
        var einsaetze = (await dienst.Speicher.EinsaetzeAsync(seit, ct)).Where(e => e.Beendet is { } b && b >= seit).ToList();
        if (einsaetze.Count == 0)
        {
            return [];
        }

        var teilnahmen = (await dienst.Speicher.TeilnahmenAsync([.. einsaetze.Select(e => e.Id)], ct))
            .Where(t => t.KontoId == kontoId)
            .GroupBy(t => t.EinsatzId)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.Angenommen).Last());
        var konfig = await dienst.KonfigurationAsync(ct);
        var liste = new List<BeendeteTeilnahmeDto>();
        foreach (var e in einsaetze.Where(e => teilnahmen.ContainsKey(e.Id)))
        {
            var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(e.EinsatztypId, ct);
            liste.Add(new BeendeteTeilnahmeDto(
                e.Id,
                e.EinsatztypId,
                e.Typname,
                e.Meldung,
                e.Beendet!.Value,
                teilnahmen[e.Id].SpezialrolleId,
                [.. konfig.Funktionen.Where(f => typ?.FunktionenAus.Contains(f) != true)]));
        }

        return liste;
    }
}

/// <summary>Verknüpfung gemeinsamer Einsätze für andere Module (gemeinsame Konferenz, PO-09).</summary>
internal sealed class VerbundZugriff(EinsatzDienst dienst) : IVerbundZugriff
{
    public async Task<VerbundZugriffDto?> VerbundAsync(Guid einsatzId, CancellationToken ct) =>
        await dienst.Speicher.VerbundAsync(einsatzId, ct) is { } v ? Dto(v) : null;

    public async Task<VerbundZugriffDto?> FuerPartnerAsync(Guid schluessel, Guid partnerId, CancellationToken ct) =>
        await dienst.Speicher.VerbundNachSchluesselAsync(schluessel, ct) is { } v
        && (v.Gastgeber ? v.HatPartner(partnerId) : v.GastgeberPartnerId == partnerId)
            ? Dto(v)
            : null;

    private static VerbundZugriffDto Dto(Domain.Verbund v) =>
        new(v.EinsatzId, v.Schluessel, v.Gastgeber, v.GastgeberPartnerId,
            [.. v.Partner.Where(p => p.EinsatzId is not null && !p.Beendet).Select(p => p.PartnerId)], v.Beendet is not null);
}
