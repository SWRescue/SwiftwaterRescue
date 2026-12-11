using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Planungen.Contracts;
using Swiftwater.Planungen.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Application;

public sealed record MeinePlanungenAbfrage(Guid KontoId);

public sealed record PlanungsanmeldungBefehl(Guid PlanungId, Guid KontoId, PlanungsanmeldungAnfrage Daten);

public sealed record PlanungStartenBefehl(Guid PlanungId, Guid KontoId);

/// <summary>
/// Planungen für Mitglieder: startbare Planungen der Übungsleitung (UE-04, UE-05), Übungsplan (UE-07), Anmeldung
/// (UE-08) und Start mit den Angemeldeten (UE-09).
/// </summary>
public sealed class PlanungenMitglieder(
    IPlanungenSpeicher speicher,
    IEinsatzkonfiguration konfiguration,
    IGruppenVerzeichnis gruppen,
    IMitgliederVerzeichnis mitglieder,
    IBerechtigungen berechtigungen,
    ISystemstart einsaetze,
    IPlanungsstart start,
    TimeProvider zeit) :
    IHandler<MeinePlanungenAbfrage, MeinePlanungenDto>,
    IHandler<PlanungsanmeldungBefehl, Erledigt>,
    IHandler<PlanungStartenBefehl, PlanungGestartetDto>
{
    public async Task<Result<MeinePlanungenDto>> Handle(MeinePlanungenAbfrage anfrage, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var alle = await speicher.PlanungenAsync(ct);
        var typen = new Dictionary<Guid, EinsatztypDto?>();
        async Task<EinsatztypDto?> TypAsync(Guid id)
        {
            if (!typen.TryGetValue(id, out var t))
            {
                t = await konfiguration.EinsatztypAsync(id, ct);
                typen[id] = t;
            }

            return t;
        }

        var startbar = new List<StartbarePlanungDto>();
        foreach (var p in alle.Where(p => !p.IstGestartet && p.Uebungsleitung.Contains(anfrage.KontoId)))
        {
            if (await TypAsync(p.EinsatztypId) is { Aktiv: true, Planungen: true } t)
            {
                startbar.Add(new StartbarePlanungDto(p.Id, p.Titel, p.Meldung, t.Name, t.Farbe, p.Beginn));
            }
        }

        // Gestartete bleiben im Plan, solange der Einsatz läuft.
        var laufend = new Dictionary<Guid, bool>();
        foreach (var p in alle.Where(p => p.ImPlan && p.IstGestartet))
        {
            laufend[p.Id] = (await einsaetze.EinsatzAsync(p.EinsatzId!.Value, ct))?.Laeuft == true;
        }

        var sichtbar = alle.Where(p => p.SichtbarImPlan(jetzt) && (!p.IstGestartet || laufend[p.Id])).ToList();
        var anmeldungen = (await speicher.AnmeldungenAsync([.. sichtbar.Where(p => p.AnmeldungAn).Select(p => p.Id)], ct)).ToLookup(a => a.PlanungId);
        var meineGruppen = await GruppenVonAsync(anfrage.KontoId, ct);
        var vorbereiten = (await berechtigungen.ImMandantAsync(anfrage.KontoId, ct)).Hat(Rechte.UebungenVorbereiten);
        IReadOnlyDictionary<Guid, string>? namen = null;

        var plan = new List<PlaneintragDto>();
        foreach (var p in sichtbar.OrderBy(p => p.Beginn))
        {
            var t = await TypAsync(p.EinsatztypId);
            AnmeldestandDto? stand = null;
            if (p.AnmeldungAn)
            {
                var liste = anmeldungen[p.Id].ToList();
                var meine = liste.FirstOrDefault(a => a.KontoId == anfrage.KontoId);
                IReadOnlyList<PlanungsanmeldungDto>? namensliste = null;
                if (vorbereiten || p.Uebungsleitung.Contains(anfrage.KontoId))
                {
                    namen ??= (await mitglieder.ImMandantAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
                    namensliste = PlanungenVerwaltung.Liste(liste, namen);
                }

                stand = new AnmeldestandDto(
                    p.AnmeldungOffen(jetzt),
                    p.DarfAnmelden(meineGruppen),
                    p.Anmeldeschluss,
                    meine?.Teilnahme,
                    meine?.Bemerkung,
                    liste.Count(a => a.Teilnahme),
                    liste.Count(a => !a.Teilnahme),
                    namensliste);
            }

            var laeuft = p.IstGestartet && laufend[p.Id];
            plan.Add(new PlaneintragDto(p.Id, p.Titel, t?.Name ?? string.Empty, t?.Farbe ?? "#888888", p.Beginn!.Value, p.Ende, p.Ort, p.Angaben, laeuft, laeuft ? p.EinsatzId : null, stand));
        }

        return new MeinePlanungenDto([.. startbar.OrderBy(s => s.Beginn ?? DateTimeOffset.MaxValue).ThenBy(s => s.Titel, StringComparer.CurrentCultureIgnoreCase)], plan);
    }

    public async Task<Result<Erledigt>> Handle(PlanungsanmeldungBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.PlanungAsync(anfrage.PlanungId, ct) is not { } p || !p.SichtbarImPlan(zeit.GetUtcNow()))
        {
            return PlanungenVerwaltung.Fehlt;
        }

        var jetzt = zeit.GetUtcNow();
        if (!p.AnmeldungOffen(jetzt))
        {
            return Fehler.Konflikt("planungen.anmeldung_geschlossen", "Die Anmeldung ist geschlossen.");
        }

        if (!p.DarfAnmelden(await GruppenVonAsync(anfrage.KontoId, ct)))
        {
            return Fehler.Verboten("planungen.anmeldung_nicht_erlaubt", "Für diese Übung können sich nur bestimmte Einsatzgruppen anmelden.");
        }

        var bisher = (await speicher.AnmeldungenAsync([p.Id], ct)).FirstOrDefault(a => a.KontoId == anfrage.KontoId);
        if (anfrage.Daten.Teilnahme is not { } teil)
        {
            if (bisher is not null)
            {
                speicher.Entfernen(bisher);
                await speicher.SpeichernAsync(ct);
            }

            return Erledigt.Wert;
        }

        if (bisher is null)
        {
            var neu = Anmeldung.Neu(p.Id, anfrage.KontoId, teil, anfrage.Daten.Bemerkung, jetzt);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            speicher.Hinzufuegen(neu.Wert);
        }
        else
        {
            var r = bisher.Aendern(teil, anfrage.Daten.Bemerkung, jetzt);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<PlanungGestartetDto>> Handle(PlanungStartenBefehl anfrage, CancellationToken ct)
    {
        // Nur die Übungsleitung sieht und startet die Planung (UE-04); andere erfahren nichts davon.
        if (await speicher.PlanungAsync(anfrage.PlanungId, ct) is not { } p || !p.Uebungsleitung.Contains(anfrage.KontoId))
        {
            return PlanungenVerwaltung.Fehlt;
        }

        if (p.IstGestartet)
        {
            return Planung.GestartetFehler();
        }

        var personen = p.Personen.ToList();
        var alle = p.Alle;
        if (p.AngemeldeteAufbieten)
        {
            var zusagen = (await speicher.AnmeldungenAsync([p.Id], ct)).Where(a => a.Teilnahme).Select(a => a.KontoId);
            personen = [.. personen.Union(zusagen).Where(k => !p.Uebungsleitung.Contains(k))];

            // «Alle» mit Anmeldung heisst: alle dürfen sich anmelden, alarmiert werden die Angemeldeten (UE-09).
            alle = false;
        }

        if (!alle && p.Gruppen.Count == 0 && personen.Count == 0 && !p.Partner.Any(x => x.Gruppen.Count > 0))
        {
            return Fehler.Konflikt("planungen.niemand", "Es ist niemand aufgeboten oder angemeldet.");
        }

        var r = await start.StartenAsync(new Planungsstart(anfrage.KontoId, p.Id, p.Titel, p.EinsatztypId, p.Meldung, p.Gruppen, personen, alle, p.Uebungsleitung,
            [.. p.Partner.Select(x => new PartnerAuswahl(x.PartnerId, x.Gruppen, x.Leitung))]), ct);
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        p.Starten(r.Wert, anfrage.KontoId, zeit.GetUtcNow());
        await speicher.SpeichernAsync(ct);
        return new PlanungGestartetDto(r.Wert);
    }

    private async Task<IReadOnlyCollection<Guid>> GruppenVonAsync(Guid kontoId, CancellationToken ct) =>
        (await gruppen.GruppenAsync(ct)).Where(g => g.Aktiv && g.Mitglieder.Contains(kontoId)).Select(g => g.Id).ToHashSet();
}
