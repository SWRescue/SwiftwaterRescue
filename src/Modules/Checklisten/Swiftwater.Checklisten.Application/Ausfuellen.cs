using Swiftwater.Checklisten.Contracts;
using Swiftwater.Checklisten.Domain;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Mittel.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Checklisten.Application;

public sealed record EinsatzChecklistenAbfrage(Guid Akteur, Guid EinsatzId);

/// <summary>Bei <paramref name="FahrzeugId"/> gilt der Befehl der Liste des Fahrzeugs; ohne Einsatz (leere Kennung) der periodischen Kontrolle.</summary>
public sealed record PunktSetzenBefehl(Guid Akteur, Guid EinsatzId, Guid ChecklisteId, string PunktId, string? Wert, Guid? FahrzeugId = null);

public sealed record MangelMeldenBefehl(Guid Akteur, Guid EinsatzId, Guid ChecklisteId, MangelAnfrage Daten, Guid? FahrzeugId = null);

public sealed record MangelZurueckziehenBefehl(Guid Akteur, Guid EinsatzId, Guid MangelId);

public sealed record ChecklisteErledigtBefehl(Guid Akteur, Guid EinsatzId, Guid ChecklisteId, bool Erledigt, Guid? FahrzeugId = null);

public sealed record MeineChecklistenAbfrage(Guid Akteur);

/// <summary>
/// Checklisten der Person im Einsatz (CL-04, CL-05) und nach dem Einsatzende (CL-06): Listen «beim Annehmen» und «vor der
/// Abfahrt» füllen aktive Teilnehmende im laufenden Einsatz aus, Listen «nach Einsatzende» alle, die teilgenommen haben,
/// bis 30 Tage nach dem Ende. Fahrzeuglisten (CL-02) gelten je Fahrzeug für die ganze Besatzung; Mängel daraus gehen in
/// die Mängelliste des Fahrzeugs (CL-08). Periodische Kontrollen (CL-07) laufen ohne Einsatz (leere Einsatzkennung).
/// Jede Änderung wird sofort gespeichert.
/// </summary>
public sealed class ChecklistenAusfuellen(
    IChecklistenSpeicher speicher,
    IEinsatzZugriff einsaetze,
    ITeilnahmeVerlauf verlauf,
    IMitgliedernamen namen,
    IFahrzeugVerzeichnis fahrzeuge,
    Fahrzeugkontrollen kontrollen,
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

        var vorlagen = (await speicher.ChecklistenAsync(ct)).OrderBy(v => v.Reihenfolge).ToList();
        var fahrzeuglisten = vorlagen.Where(v => v.Ziel == Checklistenkatalog.Fahrzeuge && v.Zeitpunkt != Checklistenkatalog.Periodisch).ToList();
        var laeufe = (await speicher.LaeufeAsync(anfrage.Akteur, [anfrage.EinsatzId], ct)).Where(l => l.FahrzeugId is null).ToList();
        var fzLaeufe = fahrzeuglisten.Count == 0 ? [] : (await speicher.EinsatzlaeufeAsync(anfrage.EinsatzId, ct)).Where(l => l.FahrzeugId is not null).ToList();
        var maengel = await speicher.MaengelAsync([.. laeufe.Concat(fzLaeufe).Select(l => l.Id)], ct);
        var n = await namen.NamenAsync(ct);
        var listen = new List<ChecklistenlaufDto>();
        foreach (var v in vorlagen)
        {
            var lauf = laeufe.FirstOrDefault(l => l.ChecklisteId == v.Id);
            if (lauf is not null ? Passt(lauf.Zeitpunkt, z.Wert.Laeuft) : Gilt(v, z.Wert))
            {
                listen.Add(Dto(v, lauf, maengel, n, anfrage.Akteur));
            }
        }

        var weitere = new List<ChecklistenlaufDto>();
        if (fahrzeuglisten.Count > 0 || fzLaeufe.Count > 0)
        {
            var mein = z.Wert.Laeuft ? await fahrzeuge.FahrzeugImEinsatzAsync(anfrage.EinsatzId, anfrage.Akteur, ct) : null;
            foreach (var f in (await fahrzeuge.FahrzeugeAsync(ct)).OrderBy(f => f.Id == mein ? 0 : 1).ThenBy(f => f.Reihenfolge))
            {
                foreach (var v in vorlagen.Where(v => v.Ziel == Checklistenkatalog.Fahrzeuge))
                {
                    var lauf = fzLaeufe.FirstOrDefault(l => l.ChecklisteId == v.Id && l.FahrzeugId == f.Id);
                    var gilt = lauf is not null
                        ? Passt(lauf.Zeitpunkt, z.Wert.Laeuft)
                        : Passt(v.Zeitpunkt, z.Wert.Laeuft) && v.GiltFuerFahrzeug(z.Wert.EinsatztypId, f.ArtId);
                    if (gilt)
                    {
                        (f.Id == mein ? listen : weitere).Add(Dto(v, lauf, maengel, n, anfrage.Akteur, f));
                    }
                }
            }
        }

        return new EinsatzChecklistenDto(listen, weitere);
    }

    public async Task<Result<ChecklistenlaufDto>> Handle(PunktSetzenBefehl anfrage, CancellationToken ct)
    {
        var l = await LaufAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.ChecklisteId, anfrage.FahrzeugId, Zweck.Aendern, ct);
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
        return await DtoAsync(l.Wert, anfrage.Akteur, ct);
    }

    public async Task<Result<ChecklistenlaufDto>> Handle(MangelMeldenBefehl anfrage, CancellationToken ct)
    {
        var l = await LaufAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.ChecklisteId, anfrage.FahrzeugId, Zweck.Aendern, ct);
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
        if (l.Wert.Lauf.FahrzeugId is { } fz
            && await fahrzeuge.MangelMeldenAsync(fz, $"{l.Wert.Lauf.Name} – {m.Wert.Punkt}: {m.Wert.Bemerkung}", m.Wert.Einsatzrelevant, anfrage.Akteur, ct) is { } uebernommen)
        {
            m.Wert.Uebernommen(uebernommen);
        }

        await speicher.SpeichernAsync(ct);
        await LoggenAsync(anfrage.EinsatzId, anfrage.Akteur, l.Wert.Lauf.Name, "mangel", m.Wert.Punkt, m.Wert.Bemerkung, ct);
        return await DtoAsync(l.Wert, anfrage.Akteur, ct);
    }

    public async Task<Result<ChecklistenlaufDto>> Handle(MangelZurueckziehenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.MangelAsync(anfrage.MangelId, ct) is not { } m || m.EinsatzId != anfrage.EinsatzId)
        {
            return Fehler.NichtGefunden("checklisten.mangel_fehlt", "Diesen Mangel gibt es nicht.");
        }

        if (await speicher.LaufAsync(m.LaufId, ct) is not { } lauf)
        {
            return Fehler.NichtGefunden("checklisten.mangel_fehlt", "Diesen Mangel gibt es nicht.");
        }

        var l = await LaufAsync(anfrage.Akteur, anfrage.EinsatzId, lauf.ChecklisteId, lauf.FahrzeugId, Zweck.Lesen, ct);
        if (!l.IstErfolg)
        {
            return l.Fehler;
        }

        if (m.KontoId != anfrage.Akteur || (lauf.FahrzeugId is null && lauf.KontoId != anfrage.Akteur))
        {
            return Fehler.Verboten("checklisten.nur_eigene", "Nur eigene Mängel lassen sich zurückziehen.");
        }

        if (lauf.Erledigt is not null)
        {
            return Checklistenlauf.AbgeschlossenFehler();
        }

        speicher.Entfernen(m);
        if (m.FahrzeugmangelId is { } fm)
        {
            await fahrzeuge.MangelEntfernenAsync(fm, ct);
        }

        await speicher.SpeichernAsync(ct);
        await LoggenAsync(anfrage.EinsatzId, anfrage.Akteur, lauf.Name, "mangel_zurueck", m.Punkt, null, ct);
        return await DtoAsync(l.Wert with { Lauf = lauf }, anfrage.Akteur, ct);
    }

    public async Task<Result<ChecklistenlaufDto>> Handle(ChecklisteErledigtBefehl anfrage, CancellationToken ct)
    {
        var l = await LaufAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.ChecklisteId, anfrage.FahrzeugId, anfrage.Erledigt ? Zweck.Erledigen : Zweck.Lesen, ct);
        if (!l.IstErfolg)
        {
            return l.Fehler;
        }

        var lauf = l.Wert.Lauf;
        if (anfrage.Erledigt == (lauf.Erledigt is not null))
        {
            return await DtoAsync(l.Wert, anfrage.Akteur, ct);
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
        return await DtoAsync(l.Wert, anfrage.Akteur, ct);
    }

    public async Task<Result<MeineChecklistenDto>> Handle(MeineChecklistenAbfrage anfrage, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var faellige = (await kontrollen.FuerAsync(anfrage.Akteur, ct)).Where(k => k.IstFaellig(jetzt)).ToList();
        var kMaengel = await speicher.MaengelAsync([.. faellige.Where(k => k.Offen is not null).Select(k => k.Offen!.Id)], ct);
        var n = await namen.NamenAsync(ct);
        List<FahrzeugkontrolleDto> kListe = [.. faellige
            .OrderBy(k => k.Faellig ?? DateTimeOffset.MinValue)
            .Select(k => new FahrzeugkontrolleDto(k.Faellig, k.LetzteErledigt, Dto(k.Vorlage, k.Offen, kMaengel, n, anfrage.Akteur, k.Fahrzeug)))];

        var teilnahmen = (await verlauf.BeendeteAsync(anfrage.Akteur, jetzt - NachEnde, ct))
            .Where(t => t.Funktionen.Contains(Funktion))
            .OrderByDescending(t => t.Beendet)
            .ToList();
        if (teilnahmen.Count == 0)
        {
            return new MeineChecklistenDto([], kListe);
        }

        var vorlagen = (await speicher.ChecklistenAsync(ct)).Where(v => v.Zeitpunkt == Checklistenkatalog.Ende).OrderBy(v => v.Reihenfolge).ToList();
        var laeufe = (await speicher.LaeufeAsync(anfrage.Akteur, [.. teilnahmen.Select(t => t.EinsatzId)], ct)).Where(l => l.FahrzeugId is null).ToList();
        var maengel = await speicher.MaengelAsync([.. laeufe.Select(l => l.Id)], ct);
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

        return new MeineChecklistenDto(offen, kListe);
    }

    private static bool Passt(string zeitpunkt, bool laeuft) =>
        laeuft ? zeitpunkt is Checklistenkatalog.Annehmen or Checklistenkatalog.Abfahrt : zeitpunkt == Checklistenkatalog.Ende;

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

    /// <summary>
    /// Liste der Person, des Fahrzeugs im Einsatz oder die periodische Kontrolle des Fahrzeugs; beim ersten Ausfüllen
    /// angelegt. Periodisch: eine begonnene Kontrolle wird fortgesetzt, nach dem Erledigen beginnt eine neue.
    /// </summary>
    private async Task<Result<Ziel>> LaufAsync(Guid akteur, Guid einsatzId, Guid checklisteId, Guid? fahrzeugId, Zweck zweck, CancellationToken ct)
    {
        var vorlage = await speicher.ChecklisteAsync(checklisteId, ct);
        FahrzeugEintrag? f = null;
        if (fahrzeugId is { } fid && (f = (await fahrzeuge.FahrzeugeAsync(ct)).FirstOrDefault(x => x.Id == fid)) is null)
        {
            return Fehlt;
        }

        if (einsatzId == Guid.Empty)
        {
            return await KontrolleAsync(akteur, vorlage, f, zweck, ct);
        }

        var z = await ZugangAsync(akteur, einsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var lauf = f is null
            ? (await speicher.LaeufeAsync(akteur, [einsatzId], ct)).FirstOrDefault(l => l.ChecklisteId == checklisteId && l.FahrzeugId is null)
            : (await speicher.EinsatzlaeufeAsync(einsatzId, ct)).FirstOrDefault(l => l.ChecklisteId == checklisteId && l.FahrzeugId == f.Id);
        if (lauf is not null)
        {
            return Passt(lauf.Zeitpunkt, z.Wert.Laeuft) ? new Ziel(vorlage, lauf, f) : Fehlt;
        }

        var gilt = vorlage is not null && (f is null
            ? Gilt(vorlage, z.Wert)
            : Passt(vorlage.Zeitpunkt, z.Wert.Laeuft) && vorlage.GiltFuerFahrzeug(z.Wert.EinsatztypId, f.ArtId));
        if (!gilt || zweck == Zweck.Lesen)
        {
            return Fehlt;
        }

        lauf = Checklistenlauf.Neu(vorlage!, einsatzId, akteur, zeit.GetUtcNow(), f?.Id);
        speicher.Hinzufuegen(lauf);
        return new Ziel(vorlage, lauf, f);
    }

    private async Task<Result<Ziel>> KontrolleAsync(Guid akteur, Checkliste? vorlage, FahrzeugEintrag? f, Zweck zweck, CancellationToken ct)
    {
        if (vorlage is null || f is null || !vorlage.PeriodischFuer(f.ArtId))
        {
            return Fehlt;
        }

        if (!await kontrollen.ZustaendigAsync(vorlage, akteur, ct))
        {
            return Fehler.Verboten("checklisten.nicht_zustaendig", "Für diese Kontrolle ist eine andere Einsatzgruppe zuständig.");
        }

        var laeufe = (await speicher.KontrollenAsync(ct)).Where(l => l.ChecklisteId == vorlage.Id && l.FahrzeugId == f.Id).OrderByDescending(l => l.Erstellt).ToList();
        var stand = Fahrzeugkontrollen.Stand(vorlage, f, laeufe);
        var jetzt = zeit.GetUtcNow();
        if (stand.Offen is { } offen)
        {
            return new Ziel(vorlage, offen, f);
        }

        var letzte = laeufe.FirstOrDefault();
        var erneuern = zweck == Zweck.Aendern || (zweck == Zweck.Erledigen && stand.IstFaellig(jetzt));
        if (letzte is not null && !erneuern)
        {
            return new Ziel(vorlage, letzte, f);
        }

        if (zweck == Zweck.Lesen)
        {
            return Fehlt;
        }

        var lauf = Checklistenlauf.Neu(vorlage, Guid.Empty, akteur, jetzt, f.Id);
        speicher.Hinzufuegen(lauf);
        return new Ziel(vorlage, lauf, f);
    }

    private async Task LoggenAsync(Guid einsatzId, Guid akteur, string liste, string aktion, string? punkt, string? bemerkung, CancellationToken ct)
    {
        if (einsatzId == Guid.Empty)
        {
            return;
        }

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

    private async Task<ChecklistenlaufDto> DtoAsync(Ziel z, Guid akteur, CancellationToken ct) =>
        Dto(z.Vorlage, z.Lauf, await speicher.MaengelAsync([z.Lauf.Id], ct), await namen.NamenAsync(ct), akteur, z.Fahrzeug);

    internal static ChecklistenlaufDto Dto(
        Checkliste? vorlage,
        Checklistenlauf? lauf,
        IReadOnlyList<Mangel> maengel,
        IReadOnlyDictionary<Guid, string> namen,
        Guid akteur,
        FahrzeugEintrag? fahrzeug = null)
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
            lauf?.ErledigtVon is { } v ? namen.GetValueOrDefault(v, "?") : null,
            fahrzeug?.Id ?? lauf?.FahrzeugId,
            fahrzeug?.Name);
    }

    private sealed record Zugang(Guid EinsatztypId, Guid? Rolle, bool Laeuft);

    private sealed record Ziel(Checkliste? Vorlage, Checklistenlauf Lauf, FahrzeugEintrag? Fahrzeug);

    private enum Zweck
    {
        /// <summary>Wert oder Mangel: legt die Liste an bzw. beginnt eine neue Kontrolle.</summary>
        Aendern,

        /// <summary>Erledigen: legt an; eine neue Kontrolle nur, wenn sie fällig ist.</summary>
        Erledigen,

        /// <summary>Wieder öffnen oder Mangel zurückziehen: nur vorhandene Listen.</summary>
        Lesen,
    }
}
