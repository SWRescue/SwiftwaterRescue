using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Planungen.Contracts;
using Swiftwater.Planungen.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Application;

public sealed record PlanungenAbfrage;

public sealed record PlanungsauswahlAbfrage;

public sealed record PlanungNeuBefehl(Guid Akteur, PlanungAnfrage Daten);

public sealed record PlanungAendernBefehl(Guid Id, PlanungAnfrage Daten);

public sealed record PlanungKopierenBefehl(Guid Id, Guid Akteur);

public sealed record PlanungZuruecksetzenBefehl(Guid Id);

public sealed record PlanungLoeschenBefehl(Guid Id);

/// <summary>Link der öffentlichen Ansicht einer Planung (OE-05).</summary>
public sealed record PlanungOeffentlichAbfrage(Guid Id);

/// <summary>Link der öffentlichen Ansicht einer Planung ein- oder ausschalten; nur vor dem Start (OE-05).</summary>
public sealed record PlanungOeffentlichBefehl(Guid Id, OeffentlichAnfrage Daten);

/// <summary>Planungen in der Verwaltung (UE-01, UE-06 bis UE-09, Recht «Übungen vorbereiten»).</summary>
public sealed class PlanungenVerwaltung(
    IPlanungenSpeicher speicher,
    IEinsatzkonfiguration konfiguration,
    IGruppenVerzeichnis gruppen,
    IMitgliederVerzeichnis mitglieder,
    ISystemstart einsaetze,
    IOeffentlicheAnsicht oeffentlich,
    TimeProvider zeit) :
    IHandler<PlanungenAbfrage, IReadOnlyList<PlanungDto>>,
    IHandler<PlanungNeuBefehl, PlanungDto>,
    IHandler<PlanungAendernBefehl, PlanungDto>,
    IHandler<PlanungKopierenBefehl, PlanungDto>,
    IHandler<PlanungZuruecksetzenBefehl, PlanungDto>,
    IHandler<PlanungLoeschenBefehl, Erledigt>,
    IHandler<PlanungOeffentlichAbfrage, OeffentlichDto>,
    IHandler<PlanungOeffentlichBefehl, OeffentlichDto>,
    IHandler<PlanungsauswahlAbfrage, PlanungsauswahlDto>
{
    public const int PlanungenMax = 500;

    internal static readonly Fehler Fehlt = Fehler.NichtGefunden("planungen.nicht_gefunden", "Diese Planung gibt es nicht.");

    public async Task<Result<IReadOnlyList<PlanungDto>>> Handle(PlanungenAbfrage anfrage, CancellationToken ct)
    {
        var alle = await speicher.PlanungenAsync(ct);
        var anmeldungen = (await speicher.AnmeldungenAsync([.. alle.Select(p => p.Id)], ct)).ToLookup(a => a.PlanungId);
        var namen = await NamenAsync(ct);
        var typen = new Dictionary<Guid, string>();
        var liste = new List<PlanungDto>();
        foreach (var p in alle.OrderBy(p => p.IstGestartet).ThenBy(p => p.Beginn ?? DateTimeOffset.MaxValue).ThenBy(p => p.Titel, StringComparer.CurrentCultureIgnoreCase))
        {
            if (!typen.TryGetValue(p.EinsatztypId, out var typ))
            {
                typ = (await konfiguration.EinsatztypAsync(p.EinsatztypId, ct))?.Name ?? string.Empty;
                typen[p.EinsatztypId] = typ;
            }

            liste.Add(Dto(p, typ, await LaeuftAsync(p, ct), Liste(anmeldungen[p.Id], namen)));
        }

        return liste;
    }

    public async Task<Result<PlanungDto>> Handle(PlanungNeuBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.PlanungenAsync(ct)).Count >= PlanungenMax)
        {
            return Fehler.Konflikt("planungen.zu_viele", $"Höchstens {PlanungenMax} Planungen.");
        }

        var daten = await PruefenAsync(anfrage.Daten, ct);
        if (!daten.IstErfolg)
        {
            return daten.Fehler;
        }

        var p = Planung.Neu(daten.Wert, anfrage.Akteur, zeit.GetUtcNow());
        if (!p.IstErfolg)
        {
            return p.Fehler;
        }

        speicher.Hinzufuegen(p.Wert);
        await speicher.SpeichernAsync(ct);
        return await DtoAsync(p.Wert, ct);
    }

    public async Task<Result<PlanungDto>> Handle(PlanungAendernBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.PlanungAsync(anfrage.Id, ct) is not { } p)
        {
            return Fehlt;
        }

        if (p.IstGestartet)
        {
            return Planung.GestartetFehler();
        }

        var daten = await PruefenAsync(anfrage.Daten, ct);
        if (!daten.IstErfolg)
        {
            return daten.Fehler;
        }

        var r = p.Aendern(daten.Wert);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        // Wer sich nicht mehr anmelden darf oder ohne Anmeldung: Antworten verwerfen.
        if (!p.AnmeldungAn)
        {
            foreach (var a in await speicher.AnmeldungenAsync([p.Id], ct))
            {
                speicher.Entfernen(a);
            }
        }

        await speicher.SpeichernAsync(ct);
        return await DtoAsync(p, ct);
    }

    public async Task<Result<PlanungDto>> Handle(PlanungKopierenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.PlanungAsync(anfrage.Id, ct) is not { } p)
        {
            return Fehlt;
        }

        if ((await speicher.PlanungenAsync(ct)).Count >= PlanungenMax)
        {
            return Fehler.Konflikt("planungen.zu_viele", $"Höchstens {PlanungenMax} Planungen.");
        }

        var kopie = p.Kopieren(anfrage.Akteur, zeit.GetUtcNow());
        speicher.Hinzufuegen(kopie);

        // Elemente ohne Freigabe mitkopieren, Bezüge auf die neuen Elemente umschreiben.
        var elemente = await speicher.ElementeAsync([p.Id], ct);
        var neueIds = elemente.ToDictionary(e => e.Id, _ => Guid.CreateVersion7());
        foreach (var e in elemente)
        {
            speicher.Hinzufuegen(e.Kopieren(kopie.Id, neueIds));
        }

        await speicher.SpeichernAsync(ct);
        return await DtoAsync(kopie, ct);
    }

    public async Task<Result<PlanungDto>> Handle(PlanungZuruecksetzenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.PlanungAsync(anfrage.Id, ct) is not { } p)
        {
            return Fehlt;
        }

        var r = p.Zuruecksetzen(await LaeuftAsync(p, ct));
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        // Neue Durchführung: Antworten der letzten gelten nicht mehr (UE-08), Elemente wieder offen (UE-03).
        foreach (var a in await speicher.AnmeldungenAsync([p.Id], ct))
        {
            speicher.Entfernen(a);
        }

        foreach (var e in await speicher.ElementeAsync([p.Id], ct))
        {
            e.Zuruecksetzen();
        }

        await speicher.SpeichernAsync(ct);
        return await DtoAsync(p, ct);
    }

    public async Task<Result<Erledigt>> Handle(PlanungLoeschenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.PlanungAsync(anfrage.Id, ct) is not { } p)
        {
            return Fehlt;
        }

        if (await LaeuftAsync(p, ct))
        {
            return Fehler.Konflikt("planungen.laeuft", "Der Einsatz läuft noch.");
        }

        foreach (var a in await speicher.AnmeldungenAsync([p.Id], ct))
        {
            speicher.Entfernen(a);
        }

        speicher.Entfernen(p);
        await speicher.SpeichernAsync(ct);
        await oeffentlich.PlanungEntfernenAsync(p.Id, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<OeffentlichDto>> Handle(PlanungOeffentlichAbfrage anfrage, CancellationToken ct) =>
        await speicher.PlanungAsync(anfrage.Id, ct) is { } p ? await oeffentlich.PlanungAsync(p.Id, ct) : Fehlt;

    public async Task<Result<OeffentlichDto>> Handle(PlanungOeffentlichBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.PlanungAsync(anfrage.Id, ct) is not { } p)
        {
            return Fehlt;
        }

        if (p.IstGestartet)
        {
            return Fehler.Konflikt("planungen.gestartet", "Die Planung ist gestartet; die öffentliche Ansicht steuert jetzt die Einsatzleitung.");
        }

        return await oeffentlich.PlanungSetzenAsync(p.Id, p.Titel, anfrage.Daten, ct);
    }

    public async Task<Result<PlanungsauswahlDto>> Handle(PlanungsauswahlAbfrage anfrage, CancellationToken ct)
    {
        var k = await konfiguration.KonfigurationAsync(ct);
        var vergleich = StringComparer.CurrentCultureIgnoreCase;
        return new PlanungsauswahlDto(
            [.. k.Einsatztypen.Where(t => t is { Aktiv: true, Planungen: true }).OrderBy(t => t.Reihenfolge).Select(t => new PlanungswahlDto(t.Id, t.Name, t.Farbe))],
            [.. (await gruppen.GruppenAsync(ct)).Where(g => g.Aktiv).OrderBy(g => g.Name, vergleich).Select(g => new PlanungswahlDto(g.Id, g.Name, g.Farbe))],
            [.. (await mitglieder.ImMandantAsync(ct)).Where(m => m.Status != MitgliedStatus.Deaktiviert).OrderBy(m => m.Name, vergleich).Select(m => new PlanungswahlDto(m.KontoId, m.Name, null))],
            [.. k.Spezialrollen.Where(r => r.Aktiv).OrderBy(r => r.Name, vergleich).Select(r => new PlanungswahlDto(r.Id, r.Name, r.Farbe))],
            [.. (await konfiguration.VorlagenAsync(ct)).Where(v => v.Aktiv).OrderBy(v => v.Name, vergleich).Select(v => new PlanungswahlDto(v.Id, v.Name, v.Farbe))]);
    }

    internal static PlanungDto Dto(Planung p, string typname, bool laeuft, IReadOnlyList<PlanungsanmeldungDto> anmeldungen) =>
        new(
            p.Id,
            new PlanungAnfrage(
                p.Titel,
                p.Meldung,
                p.EinsatztypId,
                p.Uebungsleitung,
                p.Gruppen,
                p.Personen,
                p.Alle,
                p.ImPlan,
                p.Beginn,
                p.Ende,
                p.Ort,
                p.Angaben,
                p.AnmeldungAn,
                p.AnmeldungFuerAlle,
                p.AnmeldungGruppen,
                p.Anmeldeschluss,
                p.AngemeldeteAufbieten,
                [.. p.Partner.Select(x => new PlanungPartnerDto(x.PartnerId, x.Gruppen, x.Leitung))]),
            typname,
            p.EinsatzId,
            p.Gestartet,
            laeuft,
            anmeldungen);

    internal static IReadOnlyList<PlanungsanmeldungDto> Liste(IEnumerable<Anmeldung> anmeldungen, IReadOnlyDictionary<Guid, string> namen) =>
        [.. anmeldungen
            .Select(a => new PlanungsanmeldungDto(a.KontoId, namen.GetValueOrDefault(a.KontoId, string.Empty), a.Teilnahme, a.Bemerkung, a.Zeit))
            .OrderByDescending(a => a.Teilnahme)
            .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)];

    private async Task<PlanungDto> DtoAsync(Planung p, CancellationToken ct)
    {
        var typ = (await konfiguration.EinsatztypAsync(p.EinsatztypId, ct))?.Name ?? string.Empty;
        return Dto(p, typ, await LaeuftAsync(p, ct), Liste(await speicher.AnmeldungenAsync([p.Id], ct), await NamenAsync(ct)));
    }

    private async Task<bool> LaeuftAsync(Planung p, CancellationToken ct) =>
        p.EinsatzId is { } id && (await einsaetze.EinsatzAsync(id, ct))?.Laeuft == true;

    private async Task<IReadOnlyDictionary<Guid, string>> NamenAsync(CancellationToken ct) =>
        (await mitglieder.ImMandantAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);

    /// <summary>Verweise prüfen: Typ mit «Planungen erlaubt», bestehende Gruppen, aktive oder eingeladene Personen.</summary>
    private async Task<Result<PlanungDaten>> PruefenAsync(PlanungAnfrage d, CancellationToken ct)
    {
        if (await konfiguration.EinsatztypAsync(d.EinsatztypId, ct) is not { Aktiv: true, Planungen: true })
        {
            return Fehler.Validierung("planungen.typ", "Bitte einen aktiven Einsatztyp mit «Planungen erlaubt» wählen.");
        }

        var gruppenIds = (await gruppen.GruppenAsync(ct)).Select(g => g.Id).ToHashSet();
        if ((d.Gruppen ?? []).Concat(d.AnmeldungGruppen ?? []).Any(g => !gruppenIds.Contains(g)))
        {
            return Fehler.Validierung("planungen.gruppe", "Eine gewählte Einsatzgruppe gibt es nicht.");
        }

        var personen = (await mitglieder.ImMandantAsync(ct)).Where(m => m.Status != MitgliedStatus.Deaktiviert).Select(m => m.KontoId).ToHashSet();
        if ((d.Uebungsleitung ?? []).Concat(d.Personen ?? []).Any(p => !personen.Contains(p)))
        {
            return Fehler.Validierung("planungen.person", "Eine gewählte Person ist kein aktives Mitglied.");
        }

        return new PlanungDaten(
            d.Titel,
            d.Meldung,
            d.EinsatztypId,
            d.Uebungsleitung ?? [],
            d.Gruppen ?? [],
            d.Personen ?? [],
            d.Alle,
            d.ImPlan,
            d.Beginn,
            d.Ende,
            d.Ort,
            d.Angaben,
            d.AnmeldungAn,
            d.AnmeldungFuerAlle,
            d.AnmeldungGruppen ?? [],
            d.Anmeldeschluss,
            d.AngemeldeteAufbieten,
            [.. (d.Partner ?? []).Select(x => new PlanungPartner(x.PartnerId, x.Gruppen ?? [], x.Leitung ?? []))]);
    }
}
