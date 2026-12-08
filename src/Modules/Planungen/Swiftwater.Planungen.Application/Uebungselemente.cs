using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Planungen.Contracts;
using Swiftwater.Planungen.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Application;

public sealed record UebungselementeAbfrage(Guid PlanungId);

public sealed record UebungselementNeuBefehl(Guid PlanungId, UebungselementAnfrage Daten);

public sealed record UebungselementAendernBefehl(Guid PlanungId, Guid Id, UebungselementAnfrage Daten);

public sealed record UebungselementLoeschenBefehl(Guid PlanungId, Guid Id);

public sealed record UebungsstandAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record ElementFreigebenBefehl(Guid Akteur, Guid EinsatzId, Guid ElementId, ElementfreigabeAnfrage Daten);

/// <summary>Übungselemente in der Verwaltung (UE-02, Recht «Übungen vorbereiten»).</summary>
public sealed class UebungselementeVerwaltung(IPlanungenSpeicher speicher) :
    IHandler<UebungselementeAbfrage, IReadOnlyList<UebungselementDto>>,
    IHandler<UebungselementNeuBefehl, UebungselementDto>,
    IHandler<UebungselementAendernBefehl, UebungselementDto>,
    IHandler<UebungselementLoeschenBefehl, Erledigt>
{
    private static readonly Fehler ElementFehlt = Fehler.NichtGefunden("planungen.element_nicht_gefunden", "Dieses Element gibt es nicht.");

    public async Task<Result<IReadOnlyList<UebungselementDto>>> Handle(UebungselementeAbfrage anfrage, CancellationToken ct)
    {
        if (await speicher.PlanungAsync(anfrage.PlanungId, ct) is null)
        {
            return PlanungenVerwaltung.Fehlt;
        }

        return Result.Erfolg(Uebungselemente.Liste(await speicher.ElementeAsync([anfrage.PlanungId], ct)));
    }

    public async Task<Result<UebungselementDto>> Handle(UebungselementNeuBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.PlanungAsync(anfrage.PlanungId, ct) is null)
        {
            return PlanungenVerwaltung.Fehlt;
        }

        var alle = await speicher.ElementeAsync([anfrage.PlanungId], ct);
        if (alle.Count >= Uebungselement.ProPlanungMax)
        {
            return Fehler.Konflikt("planungen.zu_viele_elemente", $"Höchstens {Uebungselement.ProPlanungMax} Elemente je Planung.");
        }

        var daten = Uebungselemente.Daten(anfrage.Daten, null, alle);
        if (!daten.IstErfolg)
        {
            return daten.Fehler;
        }

        var e = Uebungselement.Neu(anfrage.PlanungId, alle.Count == 0 ? 1 : alle.Max(x => x.Reihenfolge) + 1, daten.Wert);
        if (!e.IstErfolg)
        {
            return e.Fehler;
        }

        speicher.Hinzufuegen(e.Wert);
        await speicher.SpeichernAsync(ct);
        return Uebungselemente.Dto(e.Wert, [.. alle, e.Wert]);
    }

    public async Task<Result<UebungselementDto>> Handle(UebungselementAendernBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.ElementeAsync([anfrage.PlanungId], ct);
        if (alle.FirstOrDefault(x => x.Id == anfrage.Id) is not { } e)
        {
            return ElementFehlt;
        }

        var daten = Uebungselemente.Daten(anfrage.Daten, e.Id, alle);
        if (!daten.IstErfolg)
        {
            return daten.Fehler;
        }

        var r = e.Aendern(daten.Wert, alle.Any(x => x.BezugId == e.Id));
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Uebungselemente.Dto(e, alle);
    }

    public async Task<Result<Erledigt>> Handle(UebungselementLoeschenBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.ElementeAsync([anfrage.PlanungId], ct);
        if (alle.FirstOrDefault(x => x.Id == anfrage.Id) is not { } e)
        {
            return ElementFehlt;
        }

        if (e.IstFreigegeben)
        {
            return Uebungselement.FreigegebenFehler();
        }

        if (alle.Any(x => x.BezugId == e.Id))
        {
            return Fehler.Konflikt("planungen.element_referenziert", "Andere Elemente beziehen sich auf dieses Element.");
        }

        speicher.Entfernen(e);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>
/// Übung im laufenden Einsatz (UE-02, UE-03): Elemente für die Übungsleitung, Freigabe von Hand und automatische
/// Freigabe bei jeder Abfrage des Stands (alle offenen Karten fragen ihn regelmässig ab).
/// </summary>
public sealed class UebungImEinsatz(
    IPlanungenSpeicher speicher,
    IEinsatzZugriff einsaetze,
    IUebungsablauf ablauf,
    IEinsatzorte orte,
    TimeProvider zeit) :
    IHandler<UebungsstandAbfrage, UebungsstandDto>,
    IHandler<ElementFreigebenBefehl, UebungselementDto>
{
    private static readonly Fehler KeineUebungsleitung = Fehler.Verboten("planungen.keine_uebungsleitung", "Nur die Übungsleitung darf das.");

    public async Task<Result<UebungsstandDto>> Handle(UebungsstandAbfrage anfrage, CancellationToken ct)
    {
        var z = await einsaetze.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        if (await speicher.PlanungZuEinsatzAsync(anfrage.EinsatzId, ct) is not { Gestartet: { } start } p)
        {
            return new UebungsstandDto(false, false, null, null, null, []);
        }

        var alle = await speicher.ElementeAsync([p.Id], ct);
        if (z.Wert.Laeuft)
        {
            var jetzt = zeit.GetUtcNow();
            foreach (var e in alle.Where(e => e.Faellig(start, jetzt)))
            {
                // Eine Sichtung wartet auf ihren Rettling: Fehler hier sind kein Abbruch.
                await FreigebenAsync(p, e, alle, jetzt.AddMinutes(-(e.Vorlauf ?? 0)), null, ct);
            }
        }

        return p.Uebungsleitung.Contains(anfrage.Akteur)
            ? new UebungsstandDto(true, true, p.Id, p.Titel, start, Uebungselemente.Liste(alle))
            : new UebungsstandDto(true, false, null, null, null, []);
    }

    public async Task<Result<UebungselementDto>> Handle(ElementFreigebenBefehl anfrage, CancellationToken ct)
    {
        var z = await einsaetze.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        if (await speicher.PlanungZuEinsatzAsync(anfrage.EinsatzId, ct) is not { } p || !p.Uebungsleitung.Contains(anfrage.Akteur))
        {
            return KeineUebungsleitung;
        }

        if (!z.Wert.Laeuft)
        {
            return Fehler.Konflikt("einsatz.beendet", "Der Einsatz ist beendet.");
        }

        var alle = await speicher.ElementeAsync([p.Id], ct);
        if (alle.FirstOrDefault(x => x.Id == anfrage.ElementId) is not { } e)
        {
            return Fehler.NichtGefunden("planungen.element_nicht_gefunden", "Dieses Element gibt es nicht.");
        }

        var jetzt = zeit.GetUtcNow();
        var d = anfrage.Daten;
        if (d.MinutenVorher is < 0 or > Uebungselement.MinutenMax || (d.Zeit is { } t && (t > jetzt.AddMinutes(1) || t < jetzt.AddDays(-1))))
        {
            return Fehler.Validierung("planungen.element_zeit", "Der PLS-Zeitpunkt liegt höchstens einen Tag zurück und nicht in der Zukunft.");
        }

        var plsZeit = e.Vorlauf is { } v ? jetzt.AddMinutes(-v) : d.Zeit ?? jetzt.AddMinutes(-(d.MinutenVorher ?? 0));
        var r = await FreigebenAsync(p, e, alle, plsZeit, anfrage.Akteur, ct);
        return r.IstErfolg ? Uebungselemente.Dto(e, alle) : r.Fehler!;
    }

    /// <summary>
    /// Freigabe festhalten (nur eine gleichzeitige Anfrage gewinnt), dann im Einsatz ausführen; schlägt das fehl,
    /// ist das Element wieder offen. Die Meldung geht als Nachricht der Übungsleitung an alle.
    /// </summary>
    private async Task<Result> FreigebenAsync(Planung p, Uebungselement e, IReadOnlyList<Uebungselement> alle, DateTimeOffset plsZeit, Guid? akteur, CancellationToken ct)
    {
        var bezug = e.BezugId is { } b ? alle.FirstOrDefault(x => x.Id == b) : null;
        if (e.BezugId is not null && bezug is not { IstFreigegeben: true })
        {
            return Fehler.Konflikt("planungen.bezug_offen", "Zuerst das Element freigeben, auf das sich dieses bezieht.");
        }

        var f = e.Freigeben(zeit.GetUtcNow());
        if (!f.IstErfolg)
        {
            return f;
        }

        if (!await speicher.FreigabeSpeichernAsync(ct))
        {
            return Uebungselement.FreigegebenFehler();
        }

        var einsatzId = p.EinsatzId!.Value;
        var ergebnis = await AusfuehrenAsync(einsatzId, e, bezug, plsZeit, akteur, ct);
        if (!ergebnis.IstErfolg)
        {
            e.Zuruecksetzen();
            await speicher.SpeichernAsync(ct);
            return ergebnis.Fehler!;
        }

        e.ErgebnisSetzen(ergebnis.Wert.Id, ergebnis.Wert.Nummer);
        await speicher.SpeichernAsync(ct);
        var daten = new Dictionary<string, string> { ["art"] = Uebungselemente.Art(e.Art) };
        if (e.Name is { } name)
        {
            daten["name"] = name;
        }

        await einsaetze.LoggenAsync(einsatzId, akteur, "ex", daten, ct);
        if (e.Meldung is { } meldung && (akteur ?? (p.Uebungsleitung.Count > 0 ? p.Uebungsleitung[0] : Guid.Empty)) is var absender && absender != Guid.Empty)
        {
            await ablauf.NachrichtAsync(einsatzId, absender, meldung, ct);
        }

        return Result.Erfolg();
    }

    private async Task<Result<(Guid? Id, int? Nummer)>> AusfuehrenAsync(Guid einsatzId, Uebungselement e, Uebungselement? bezug, DateTimeOffset plsZeit, Guid? akteur, CancellationToken ct)
    {
        switch (e.Art)
        {
            case Elementart.Pls:
                {
                    var r = await orte.UebungsPlsAsync(einsatzId, null, null, e.Breite!.Value, e.Laenge!.Value, plsZeit, akteur, ct);
                    return r.IstErfolg ? (null, null) : r.Fehler!;
                }

            case Elementart.Rettling:
            case Elementart.Sichtung:
                {
                    UebungsrettlingDto rettling;
                    if (bezug?.ErgebnisId is { } rid)
                    {
                        if (await ablauf.RettlingSuchenAsync(einsatzId, rid, ct) is not { } vorhanden)
                        {
                            return Fehler.Konflikt("planungen.rettling_weg", "Den Rettling dieser Sichtung gibt es nicht mehr.");
                        }

                        rettling = vorhanden;
                    }
                    else
                    {
                        var neu = await ablauf.RettlingAsync(einsatzId, akteur, e.Name, e.Beschreibung, ct);
                        if (!neu.IstErfolg)
                        {
                            return neu.Fehler;
                        }

                        rettling = neu.Wert;
                    }

                    var r = await orte.UebungsPlsAsync(einsatzId, rettling.Id, rettling.Nummer, e.Breite!.Value, e.Laenge!.Value, plsZeit, akteur, ct);
                    return r.IstErfolg ? (rettling.Id, rettling.Nummer) : r.Fehler!;
                }

            case Elementart.Extern:
                {
                    var neu = await ablauf.ExterneAsync(einsatzId, akteur, new ExterneAnfrage(e.Name, e.Beschreibung, e.SpezialrolleId, e.Kuerzel, e.Farbe, e.Breite, e.Laenge, e.VorlageId), ct);
                    return neu.IstErfolg ? (neu.Wert, null) : neu.Fehler;
                }

            default:
                {
                    var r = bezug?.ErgebnisId is { } xid ? await ablauf.ExterneEntfernenAsync(einsatzId, akteur, xid, ct) : Result.Erfolg();
                    return r.IstErfolg ? (null, null) : r.Fehler!;
                }
        }
    }
}

/// <summary>Abbildung und Prüfung der Übungselemente.</summary>
internal static class Uebungselemente
{
    private static readonly (Elementart Art, string Name)[] Arten =
    [
        (Elementart.Pls, "pls"),
        (Elementart.Rettling, "rettling"),
        (Elementart.Sichtung, "sichtung"),
        (Elementart.Extern, "extern"),
        (Elementart.ExternWeg, "extern_weg"),
    ];

    public static string Art(Elementart art) => Array.Find(Arten, a => a.Art == art).Name;

    public static IReadOnlyList<UebungselementDto> Liste(IReadOnlyList<Uebungselement> alle) => [.. alle.Select(e => Dto(e, alle))];

    public static UebungselementDto Dto(Uebungselement e, IReadOnlyList<Uebungselement> alle) =>
        new(
            e.Id,
            new UebungselementAnfrage(Art(e.Art), e.Breite, e.Laenge, e.Vorlauf, e.Automatisch, e.Meldung, e.BezugId, e.Name, e.Beschreibung, e.Kuerzel, e.Farbe, e.SpezialrolleId, e.VorlageId),
            e.Freigegeben,
            alle.Any(x => x.BezugId == e.Id));

    /// <summary>Art lesen und Bezug prüfen: Sichtung → Element «rettling», Entfernen → Element «extern» derselben Planung.</summary>
    public static Result<ElementDaten> Daten(UebungselementAnfrage d, Guid? selbst, IReadOnlyList<Uebungselement> alle)
    {
        if (Array.Find(Arten, a => a.Name == d.Art) is not { Name: not null } art)
        {
            return Fehler.Validierung("planungen.element_art", "Unbekannte Art.");
        }

        if (d.BezugId is { } b)
        {
            var erwartet = art.Art switch
            {
                Elementart.Sichtung => Elementart.Rettling,
                Elementart.ExternWeg => Elementart.Extern,
                _ => (Elementart?)null,
            };
            if (erwartet is null || b == selbst || alle.FirstOrDefault(x => x.Id == b)?.Art != erwartet)
            {
                return Fehler.Validierung("planungen.element_bezug", "Dieser Bezug passt nicht zur Art.");
            }
        }

        return new ElementDaten(art.Art, d.Breite, d.Laenge, d.Vorlauf, d.Automatisch, d.Meldung, d.BezugId, d.Name, d.Beschreibung, d.Kuerzel, d.Farbe, d.SpezialrolleId, d.VorlageId);
    }
}
