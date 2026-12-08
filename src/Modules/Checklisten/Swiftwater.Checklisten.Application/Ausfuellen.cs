using Swiftwater.Checklisten.Contracts;
using Swiftwater.Checklisten.Domain;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Checklisten.Application;

public sealed record EinsatzChecklistenAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record PunktSetzenBefehl(Guid Akteur, Guid EinsatzId, Guid ChecklisteId, string PunktId, string? Wert);

public sealed record MangelMeldenBefehl(Guid Akteur, Guid EinsatzId, Guid ChecklisteId, MangelAnfrage Daten);

public sealed record MangelZurueckziehenBefehl(Guid Akteur, Guid EinsatzId, Guid MangelId);

public sealed record ChecklisteErledigtBefehl(Guid Akteur, Guid EinsatzId, Guid ChecklisteId, bool Erledigt);

public sealed record MeineChecklistenAbfrage(Guid Akteur);

/// <summary>
/// Checklisten der Person im Einsatz (CL-04, CL-05) und nach dem Einsatzende (CL-06): Listen «beim Annehmen» und «vor der
/// Abfahrt» füllen aktive Teilnehmende im laufenden Einsatz aus, Listen «nach Einsatzende» alle, die teilgenommen haben,
/// bis 30 Tage nach dem Ende. Jede Änderung wird sofort gespeichert.
/// </summary>
public sealed class ChecklistenAusfuellen(
    IChecklistenSpeicher speicher,
    IEinsatzZugriff einsaetze,
    ITeilnahmeVerlauf verlauf,
    IMitgliedernamen namen,
    TimeProvider zeit) :
    IHandler<EinsatzChecklistenAbfrage, EinsatzChecklistenDto>,
    IHandler<PunktSetzenBefehl, ChecklistenlaufDto>,
    IHandler<MangelMeldenBefehl, ChecklistenlaufDto>,
    IHandler<MangelZurueckziehenBefehl, ChecklistenlaufDto>,
    IHandler<ChecklisteErledigtBefehl, ChecklistenlaufDto>,
    IHandler<MeineChecklistenAbfrage, MeineChecklistenDto>
{
    public const string Funktion = "check";

    /// <summary>So lange nach dem Einsatzende bleiben Listen «nach Einsatzende» offen (CL-06).</summary>
    public static readonly TimeSpan NachEnde = TimeSpan.FromDays(30);

    private static readonly Fehler FunktionAus = Fehler.Verboten("checklisten.funktion_aus", "Checklisten sind bei diesem Einsatztyp ausgeschaltet.");

    private static readonly Fehler Fehlt = Fehler.NichtGefunden("checklisten.nicht_gefunden", "Diese Checkliste gibt es nicht.");

    public async Task<Result<EinsatzChecklistenDto>> Handle(EinsatzChecklistenAbfrage anfrage, CancellationToken ct)
    {
        var z = await ZugangAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var vorlagen = await speicher.ChecklistenAsync(ct);
        var laeufe = await speicher.LaeufeAsync(anfrage.Akteur, [anfrage.EinsatzId], ct);
        var maengel = await speicher.MaengelAsync([.. laeufe.Select(l => l.Id)], ct);
        var n = await namen.NamenAsync(ct);
        var listen = new List<ChecklistenlaufDto>();
        foreach (var v in vorlagen.OrderBy(v => v.Reihenfolge))
        {
            var lauf = laeufe.FirstOrDefault(l => l.ChecklisteId == v.Id);
            if (lauf is not null ? Passt(lauf.Zeitpunkt, z.Wert.Laeuft) : Gilt(v, z.Wert))
            {
                listen.Add(Dto(v, lauf, maengel, n, anfrage.Akteur));
            }
        }

        return new EinsatzChecklistenDto(listen);
    }

    public async Task<Result<ChecklistenlaufDto>> Handle(PunktSetzenBefehl anfrage, CancellationToken ct)
    {
        var l = await LaufAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.ChecklisteId, ct);
        if (!l.IstErfolg)
        {
            return l.Fehler;
        }

        var r = l.Wert.Lauf.Setzen(anfrage.PunktId, anfrage.Wert, anfrage.Akteur, zeit.GetUtcNow());
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return await DtoAsync(l.Wert.Vorlage, l.Wert.Lauf, anfrage.Akteur, ct);
    }

    public async Task<Result<ChecklistenlaufDto>> Handle(MangelMeldenBefehl anfrage, CancellationToken ct)
    {
        var l = await LaufAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.ChecklisteId, ct);
        if (!l.IstErfolg)
        {
            return l.Fehler;
        }

        var d = anfrage.Daten;
        var m = Mangel.Melden(l.Wert.Lauf, d.PunktId, d.Bemerkung, d.Einsatzrelevant, anfrage.Akteur, zeit.GetUtcNow());
        if (!m.IstErfolg)
        {
            return m.Fehler;
        }

        speicher.Hinzufuegen(m.Wert);
        await speicher.SpeichernAsync(ct);
        await LoggenAsync(anfrage.EinsatzId, anfrage.Akteur, l.Wert.Lauf.Name, "mangel", m.Wert.Punkt, m.Wert.Bemerkung, ct);
        return await DtoAsync(l.Wert.Vorlage, l.Wert.Lauf, anfrage.Akteur, ct);
    }

    public async Task<Result<ChecklistenlaufDto>> Handle(MangelZurueckziehenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.MangelAsync(anfrage.MangelId, ct) is not { } m || m.EinsatzId != anfrage.EinsatzId)
        {
            return Fehler.NichtGefunden("checklisten.mangel_fehlt", "Diesen Mangel gibt es nicht.");
        }

        var z = await ZugangAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var lauf = (await speicher.LaeufeAsync(anfrage.Akteur, [anfrage.EinsatzId], ct)).FirstOrDefault(l => l.Id == m.LaufId);
        if (lauf is null || m.KontoId != anfrage.Akteur)
        {
            return Fehler.Verboten("checklisten.nur_eigene", "Nur eigene Mängel lassen sich zurückziehen.");
        }

        if (lauf.Erledigt is not null)
        {
            return Checklistenlauf.AbgeschlossenFehler();
        }

        speicher.Entfernen(m);
        await speicher.SpeichernAsync(ct);
        await LoggenAsync(anfrage.EinsatzId, anfrage.Akteur, lauf.Name, "mangel_zurueck", m.Punkt, null, ct);
        return await DtoAsync(await speicher.ChecklisteAsync(lauf.ChecklisteId, ct), lauf, anfrage.Akteur, ct);
    }

    public async Task<Result<ChecklistenlaufDto>> Handle(ChecklisteErledigtBefehl anfrage, CancellationToken ct)
    {
        var l = await LaufAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.ChecklisteId, ct);
        if (!l.IstErfolg)
        {
            return l.Fehler;
        }

        var lauf = l.Wert.Lauf;
        if (anfrage.Erledigt == (lauf.Erledigt is not null))
        {
            return await DtoAsync(l.Wert.Vorlage, lauf, anfrage.Akteur, ct);
        }

        if (anfrage.Erledigt)
        {
            lauf.Abschliessen(anfrage.Akteur, zeit.GetUtcNow());
        }
        else
        {
            lauf.WiederOeffnen();
        }

        await speicher.SpeichernAsync(ct);
        await LoggenAsync(anfrage.EinsatzId, anfrage.Akteur, lauf.Name, anfrage.Erledigt ? "erledigt" : "geoeffnet", null, null, ct);
        return await DtoAsync(l.Wert.Vorlage, lauf, anfrage.Akteur, ct);
    }

    public async Task<Result<MeineChecklistenDto>> Handle(MeineChecklistenAbfrage anfrage, CancellationToken ct)
    {
        var teilnahmen = (await verlauf.BeendeteAsync(anfrage.Akteur, zeit.GetUtcNow() - NachEnde, ct))
            .Where(t => t.Funktionen.Contains(Funktion))
            .OrderByDescending(t => t.Beendet)
            .ToList();
        if (teilnahmen.Count == 0)
        {
            return new MeineChecklistenDto([]);
        }

        var vorlagen = (await speicher.ChecklistenAsync(ct)).Where(v => v.Zeitpunkt == Checklistenkatalog.Ende).OrderBy(v => v.Reihenfolge).ToList();
        var laeufe = await speicher.LaeufeAsync(anfrage.Akteur, [.. teilnahmen.Select(t => t.EinsatzId)], ct);
        var maengel = await speicher.MaengelAsync([.. laeufe.Select(l => l.Id)], ct);
        var n = await namen.NamenAsync(ct);
        var offen = new List<OffeneChecklisteDto>();
        foreach (var t in teilnahmen)
        {
            foreach (var v in vorlagen.Where(v => v.GiltFuer(t.EinsatztypId, t.SpezialrolleId)))
            {
                var lauf = laeufe.FirstOrDefault(l => l.EinsatzId == t.EinsatzId && l.ChecklisteId == v.Id);
                if (lauf?.Erledigt is null)
                {
                    offen.Add(new OffeneChecklisteDto(t.EinsatzId, t.Typname, t.Meldung, t.Beendet, Dto(v, lauf, maengel, n, anfrage.Akteur)));
                }
            }
        }

        return new MeineChecklistenDto(offen);
    }

    private static bool Passt(string zeitpunkt, bool laeuft) => laeuft ? zeitpunkt != Checklistenkatalog.Ende : zeitpunkt == Checklistenkatalog.Ende;

    private static bool Gilt(Checkliste v, Zugang z) => Passt(v.Zeitpunkt, z.Laeuft) && v.GiltFuer(z.EinsatztypId, z.Rolle);

    private async Task<Result<Zugang>> ZugangAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var e = await einsaetze.LadenAsync(akteur, einsatzId, ct);
        if (e.IstErfolg && e.Wert.Laeuft)
        {
            if (!e.Wert.FunktionAn(Funktion))
            {
                return FunktionAus;
            }

            if (!e.Wert.Teilnehmend)
            {
                return Fehler.Verboten("checklisten.kein_zugriff", "Checklisten füllen die Teilnehmenden aus.");
            }

            var kraefte = await einsaetze.EinsatzkraefteAsync(akteur, einsatzId, ct);
            var rolle = kraefte.IstErfolg ? kraefte.Wert.FirstOrDefault(k => k.KontoId == akteur)?.SpezialrolleId : null;
            return new Zugang(e.Wert.EinsatztypId, rolle, true);
        }

        // Nach dem Ende zählt die frühere Teilnahme, auch wenn der Einsatz in der Übersicht nicht mehr erscheint.
        var t = (await verlauf.BeendeteAsync(akteur, zeit.GetUtcNow() - NachEnde, ct)).FirstOrDefault(x => x.EinsatzId == einsatzId);
        if (t is null)
        {
            return e.IstErfolg
                ? Fehler.Verboten("checklisten.abgelaufen", "Listen nach dem Einsatz füllen die Teilnehmenden bis 30 Tage nach dem Ende aus.")
                : e.Fehler;
        }

        return t.Funktionen.Contains(Funktion) ? new Zugang(t.EinsatztypId, t.SpezialrolleId, false) : FunktionAus;
    }

    /// <summary>Liste der Person zu einer Vorlage; beim ersten Ausfüllen angelegt.</summary>
    private async Task<Result<(Checkliste? Vorlage, Checklistenlauf Lauf)>> LaufAsync(Guid akteur, Guid einsatzId, Guid checklisteId, CancellationToken ct)
    {
        var z = await ZugangAsync(akteur, einsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var vorlage = await speicher.ChecklisteAsync(checklisteId, ct);
        var lauf = (await speicher.LaeufeAsync(akteur, [einsatzId], ct)).FirstOrDefault(l => l.ChecklisteId == checklisteId);
        if (lauf is not null)
        {
            return Passt(lauf.Zeitpunkt, z.Wert.Laeuft) ? (vorlage, lauf) : Fehlt;
        }

        if (vorlage is null || !Gilt(vorlage, z.Wert))
        {
            return Fehlt;
        }

        lauf = Checklistenlauf.Neu(vorlage, einsatzId, akteur, zeit.GetUtcNow());
        speicher.Hinzufuegen(lauf);
        return (vorlage, lauf);
    }

    private async Task LoggenAsync(Guid einsatzId, Guid akteur, string liste, string aktion, string? punkt, string? bemerkung, CancellationToken ct)
    {
        var daten = new Dictionary<string, string> { ["liste"] = liste };
        if (punkt is not null)
        {
            daten["punkt"] = punkt;
        }

        if (bemerkung is not null)
        {
            daten["bemerkung"] = bemerkung;
        }

        // Art je Aktion (checkliste_mangel, checkliste_mangel_zurueck, checkliste_erledigt, checkliste_geoeffnet).
        await einsaetze.LoggenAsync(einsatzId, akteur, "checkliste_" + aktion, daten, ct);
    }

    private async Task<ChecklistenlaufDto> DtoAsync(Checkliste? vorlage, Checklistenlauf lauf, Guid akteur, CancellationToken ct) =>
        Dto(vorlage, lauf, await speicher.MaengelAsync([lauf.Id], ct), await namen.NamenAsync(ct), akteur);

    internal static ChecklistenlaufDto Dto(Checkliste? vorlage, Checklistenlauf? lauf, IReadOnlyList<Mangel> maengel, IReadOnlyDictionary<Guid, string> namen, Guid akteur)
    {
        var punkte = lauf?.Punkte ?? vorlage?.Punkte ?? [];
        var eigene = lauf is null ? [] : maengel.Where(m => m.LaufId == lauf.Id).OrderBy(m => m.Gemeldet).ToList();
        var offen = lauf?.Erledigt is null;
        return new ChecklistenlaufDto(
            lauf?.ChecklisteId ?? vorlage!.Id,
            lauf?.Name ?? vorlage!.Name,
            vorlage?.Beschreibung,
            lauf?.Zeitpunkt ?? vorlage!.Zeitpunkt,
            [.. punkte.Select(p =>
            {
                var w = lauf?.Werte.FirstOrDefault(x => x.PunktId == p.Id);
                return new LaufpunktDto(
                    p.Id,
                    p.Text,
                    p.Art,
                    w?.Wert,
                    w?.Zeit,
                    [.. eigene.Where(m => m.PunktId == p.Id).Select(m => new ChecklistenmangelDto(
                        m.Id, m.PunktId, m.Bemerkung, m.Einsatzrelevant, namen.GetValueOrDefault(m.KontoId, "?"), m.Gemeldet, offen && m.KontoId == akteur))]);
            })],
            lauf is not null && (lauf.Werte.Count > 0 || eigene.Count > 0),
            lauf?.Erledigt,
            lauf?.ErledigtVon is { } v ? namen.GetValueOrDefault(v, "?") : null);
    }

    private sealed record Zugang(Guid EinsatztypId, Guid? Rolle, bool Laeuft);
}
