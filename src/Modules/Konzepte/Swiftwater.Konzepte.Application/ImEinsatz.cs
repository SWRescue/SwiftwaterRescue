using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Konzepte.Contracts;
using Swiftwater.Konzepte.Domain;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Konzepte.Application;

public sealed record EinsatzkonzepteAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record KonzeptLadenBefehl(Guid Akteur, Guid EinsatzId, Guid KonzeptId, KonzeptLadenAnfrage Daten);

public sealed record KonzeptOffeneBefehl(Guid Akteur, Guid EinsatzId, Guid KonzeptId, KonzeptOffeneAnfrage Daten);

public sealed record KonzeptEntfernenBefehl(Guid Akteur, Guid EinsatzId, Guid KonzeptId);

public sealed record KonzeptVorschlagVerwerfenBefehl(Guid Akteur, Guid EinsatzId, Guid KonzeptId);

public sealed record AnschlussBefehl(Guid Akteur, Guid EinsatzId, Guid KonzeptId);

/// <summary>
/// Einsatzkonzepte im laufenden Einsatz (KZ-04 bis KZ-09). Die Prüfung der PLS, das automatische Laden und das
/// Senden der Aufträge an später eintreffende Personen laufen bei jeder Abfrage (alle offenen Karten fragen
/// regelmässig ab); doppelte Ausführung verhindern der eindeutige Index je Einsatz und Konzept und die Version.
/// </summary>
public sealed class KonzepteImEinsatz(
    IKonzepteSpeicher speicher,
    IEinsatzZugriff einsaetze,
    IEinsatzkonfiguration konfiguration,
    IEinsatzorte orte,
    IKonzeptlage lage,
    IUebungsablauf ablauf,
    ISystemstart system,
    IGeraeteversand geraete,
    TimeProvider zeit) :
    IHandler<EinsatzkonzepteAbfrage, EinsatzkonzepteDto>,
    IHandler<KonzeptLadenBefehl, EinsatzkonzepteDto>,
    IHandler<KonzeptOffeneBefehl, EinsatzkonzepteDto>,
    IHandler<KonzeptEntfernenBefehl, EinsatzkonzepteDto>,
    IHandler<KonzeptVorschlagVerwerfenBefehl, EinsatzkonzepteDto>,
    IHandler<AnschlussBefehl, EinsatzkonzepteDto>
{
    private static readonly Fehler FunktionAus = Fehler.Verboten("konzepte.funktion_aus", "Einsatzkonzepte sind bei diesem Einsatztyp ausgeschaltet.");
    private static readonly Fehler KeineLeitung = Fehler.Verboten("einsatz.keine_leitung", "Nur die Einsatzleitung darf das.");
    private static readonly Fehler Fehlt = Fehler.NichtGefunden("konzepte.nicht_gefunden", "Dieses Einsatzkonzept gibt es nicht.");
    private static readonly Fehler Gleichzeitig = Fehler.Konflikt("konzepte.gleichzeitig", "Jemand anders hat das Konzept gerade geändert. Bitte erneut versuchen.");

    public async Task<Result<EinsatzkonzepteDto>> Handle(EinsatzkonzepteAbfrage anfrage, CancellationToken ct)
    {
        var z = await ZugriffAsync(anfrage.Akteur, anfrage.EinsatzId, false, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var lauf = z.Wert;
        if (lauf.Einsatz.Laeuft)
        {
            await PlsPruefenAsync(lauf, ct);
            await AuftraegeSendenAsync(lauf.Einsatz.Id, ct);
        }

        return await StandAsync(lauf, ct);
    }

    public async Task<Result<EinsatzkonzepteDto>> Handle(KonzeptLadenBefehl anfrage, CancellationToken ct)
    {
        var z = await ZugriffAsync(anfrage.Akteur, anfrage.EinsatzId, true, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var lauf = z.Wert;
        if (lauf.Konzepte.FirstOrDefault(k => k.Id == anfrage.KonzeptId) is not { } k || Verhalten(lauf, k) == Konzeptverhalten.Aus)
        {
            return Fehlt;
        }

        var ladung = (await speicher.LadungenAsync(lauf.Einsatz.Id, ct)).FirstOrDefault(l => l.KonzeptId == k.Id);
        if (ladung is null)
        {
            ladung = Konzeptladung.Vorschlagen(lauf.Einsatz.Id, k.Id, k.Name, false, zeit.GetUtcNow());
            speicher.Hinzufuegen(ladung);
        }

        var gewaehlt = (anfrage.Daten.Elemente ?? []).ToHashSet();
        var r = await LadenAsync(ladung, k, k.Elemente.Where(e => gewaehlt.Contains(e.Id)), anfrage.Akteur, ct);
        return r.IstErfolg ? await StandAsync(lauf, ct) : r.Fehler!;
    }

    public async Task<Result<EinsatzkonzepteDto>> Handle(KonzeptOffeneBefehl anfrage, CancellationToken ct)
    {
        var z = await ZugriffAsync(anfrage.Akteur, anfrage.EinsatzId, true, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var lauf = z.Wert;
        var ladung = (await speicher.LadungenAsync(lauf.Einsatz.Id, ct)).FirstOrDefault(l => l.KonzeptId == anfrage.KonzeptId && l.IstGeladen);
        var k = (await speicher.KonzepteAsync(ct)).FirstOrDefault(x => x.Id == anfrage.KonzeptId);
        if (ladung is null || k is null)
        {
            return Fehlt;
        }

        var elemente = k.Elemente.Where(e => ladung.Offen.Contains(e.Id) && (anfrage.Daten.Elemente ?? []).Contains(e.Id)).ToList();
        foreach (var e in elemente)
        {
            ladung.Erledigt(e.Id, anfrage.Akteur);
            if (anfrage.Daten.Ausloesen && e.Art != Konzeptelementart.Posten)
            {
                ladung.ObjektHinzufuegen(e.Id, Guid.Empty, false);
            }
        }

        if (!await speicher.VersuchenAsync(ct))
        {
            return Gleichzeitig;
        }

        if (anfrage.Daten.Ausloesen)
        {
            foreach (var e in elemente.Where(e => e.Art != Konzeptelementart.Posten))
            {
                await AusloesenAsync(lauf.Einsatz.Id, e, anfrage.Akteur, ct);
            }

            await AuftraegeSendenAsync(lauf.Einsatz.Id, ct);
        }
        else
        {
            // Verworfene Posten behalten ihre Markierung, die Zuteilung entfällt (als gesendet vermerkt).
            foreach (var e in elemente.Where(e => e.Art == Konzeptelementart.Posten))
            {
                ladung.Senden(e.Id, Guid.Empty);
            }

            await speicher.SpeichernAsync(ct);
        }

        await einsaetze.GeaendertAsync(lauf.Einsatz.Id, ct);
        return await StandAsync(lauf, ct);
    }

    /// <summary>Markierungen, Bereiche, Linien und Externe des Konzepts verschwinden; Nachrichten und Nachbieten bleiben (KZ-09).</summary>
    public async Task<Result<EinsatzkonzepteDto>> Handle(KonzeptEntfernenBefehl anfrage, CancellationToken ct)
    {
        var z = await ZugriffAsync(anfrage.Akteur, anfrage.EinsatzId, true, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var lauf = z.Wert;
        if ((await speicher.LadungenAsync(lauf.Einsatz.Id, ct)).FirstOrDefault(l => l.KonzeptId == anfrage.KonzeptId && l.IstGeladen) is not { } ladung)
        {
            return Fehlt;
        }

        var externe = ladung.Objekte.Where(o => o.Extern).Select(o => o.ObjektId).ToList();
        ladung.Entfernen();
        if (!await speicher.VersuchenAsync(ct))
        {
            return Gleichzeitig;
        }

        var anzahl = await lage.KonzeptEntfernenAsync(lauf.Einsatz.Id, ladung.KonzeptId, anfrage.Akteur, ct);
        foreach (var x in externe)
        {
            await ablauf.ExterneEntfernenAsync(lauf.Einsatz.Id, anfrage.Akteur, x, ct);
        }

        await einsaetze.LoggenAsync(
            lauf.Einsatz.Id,
            anfrage.Akteur,
            "konzept_entfernt",
            new Dictionary<string, string> { ["name"] = ladung.Name, ["anzahl"] = (anzahl + externe.Count).ToString(System.Globalization.CultureInfo.InvariantCulture) },
            ct);
        await einsaetze.GeaendertAsync(lauf.Einsatz.Id, ct);
        return await StandAsync(lauf, ct);
    }

    public async Task<Result<EinsatzkonzepteDto>> Handle(KonzeptVorschlagVerwerfenBefehl anfrage, CancellationToken ct)
    {
        var z = await ZugriffAsync(anfrage.Akteur, anfrage.EinsatzId, true, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var lauf = z.Wert;
        if ((await speicher.LadungenAsync(lauf.Einsatz.Id, ct)).FirstOrDefault(l => l.KonzeptId == anfrage.KonzeptId && l.Zustand == Ladezustand.Vorschlag) is { } ladung)
        {
            ladung.Verwerfen();
            if (!await speicher.VersuchenAsync(ct))
            {
                return Gleichzeitig;
            }
        }

        return await StandAsync(lauf, ct);
    }

    /// <summary>
    /// Das Suchgebiet erreicht den Geltungsbereich (die Karte berechnet es): Anschlusskonzept vorschlagen, nie
    /// automatisch laden und je Einsatz höchstens einmal (KZ-08).
    /// </summary>
    public async Task<Result<EinsatzkonzepteDto>> Handle(AnschlussBefehl anfrage, CancellationToken ct)
    {
        var z = await ZugriffAsync(anfrage.Akteur, anfrage.EinsatzId, true, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var lauf = z.Wert;
        if (lauf.Anschluss && lauf.Einsatz.Laeuft
            && lauf.Konzepte.FirstOrDefault(k => k.Id == anfrage.KonzeptId) is { } k && Verhalten(lauf, k) != Konzeptverhalten.Aus
            && (await speicher.LadungenAsync(lauf.Einsatz.Id, ct)).All(l => l.KonzeptId != k.Id))
        {
            speicher.Hinzufuegen(Konzeptladung.Vorschlagen(lauf.Einsatz.Id, k.Id, k.Name, true, zeit.GetUtcNow()));
            if (await speicher.VersuchenAsync(ct))
            {
                await einsaetze.LoggenAsync(lauf.Einsatz.Id, null, "konzept_vorschlag", new Dictionary<string, string> { ["name"] = k.Name }, ct);
            }
        }

        return await StandAsync(lauf, ct);
    }

    private static Konzeptverhalten Verhalten(Lauf lauf, Konzept k) => k.Verhalten ?? lauf.Typverhalten;

    private static string Auftragstext(Konzeptelement e)
    {
        var teile = new[] { e.Name, e.Text, e.Fahrzeug }.Where(s => !string.IsNullOrWhiteSpace(s));
        return string.Join(" – ", teile);
    }

    /// <summary>Einsatz laden, Funktion prüfen, aktive Konzepte für den Typ.</summary>
    private async Task<Result<Lauf>> ZugriffAsync(Guid akteur, Guid einsatzId, bool leitung, CancellationToken ct)
    {
        var z = await einsaetze.LadenAsync(akteur, einsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler;
        }

        var e = z.Wert;
        if (!e.FunktionAn("cc"))
        {
            return FunktionAus;
        }

        if (leitung && !e.Leitung)
        {
            return KeineLeitung;
        }

        if (leitung && !e.Laeuft)
        {
            return Fehler.Konflikt("einsatz.beendet", "Der Einsatz ist beendet.");
        }

        var typ = await konfiguration.EinsatztypAsync(e.EinsatztypId, ct);
        var v = (await speicher.TypverhaltenAsync(ct)).FirstOrDefault(x => x.EinsatztypId == e.EinsatztypId);
        var konzepte = (await speicher.KonzepteAsync(ct)).Where(k => k.Aktiv && k.FuerTyp(e.EinsatztypId)).OrderBy(k => k.Sortierung).ToList();
        return new Lauf(e, v?.Verhalten ?? Typverhalten.Standard(typ?.Planungen == true), v?.Anschluss ?? true, konzepte);
    }

    /// <summary>
    /// PLS im Geltungsbereich (KZ-04): je Konzept höchstens einmal vorschlagen bzw. automatisch laden. Die neue Zeile
    /// wird zuerst gespeichert; eine gleichzeitige Abfrage scheitert am eindeutigen Index und tut nichts.
    /// </summary>
    private async Task PlsPruefenAsync(Lauf lauf, CancellationToken ct)
    {
        var kandidaten = lauf.Konzepte.Where(k => Verhalten(lauf, k) is Konzeptverhalten.Vorschlagen or Konzeptverhalten.Automatisch).ToList();
        if (kandidaten.Count == 0)
        {
            return;
        }

        var pls = await orte.PlsAsync(lauf.Einsatz.Id, ct);
        var vorhanden = (await speicher.LadungenAsync(lauf.Einsatz.Id, ct)).Select(l => l.KonzeptId).ToHashSet();
        foreach (var k in kandidaten.Where(k => !vorhanden.Contains(k.Id) && pls.Any(p => k.Trifft(p.Breite, p.Laenge))))
        {
            var ladung = Konzeptladung.Vorschlagen(lauf.Einsatz.Id, k.Id, k.Name, false, zeit.GetUtcNow());
            speicher.Hinzufuegen(ladung);
            if (!await speicher.VersuchenAsync(ct))
            {
                continue;
            }

            if (Verhalten(lauf, k) == Konzeptverhalten.Automatisch)
            {
                await LadenAsync(ladung, k, k.Elemente.Where(e => e.Vorausgewaehlt), null, ct);
            }
            else
            {
                await einsaetze.LoggenAsync(lauf.Einsatz.Id, null, "konzept_vorschlag", new Dictionary<string, string> { ["name"] = k.Name }, ct);
                await einsaetze.GeaendertAsync(lauf.Einsatz.Id, ct);
            }
        }
    }

    /// <summary>
    /// Elemente laden (KZ-05 bis KZ-07): Markierungen und Externe sofort; Nachrichten, Nachbieten und Zuteilungen
    /// der Posten löst die ladende Person aus, beim automatischen Laden bleiben sie offen.
    /// </summary>
    private async Task<Result> LadenAsync(Konzeptladung ladung, Konzept k, IEnumerable<Konzeptelement> gewaehlt, Guid? akteur, CancellationToken ct)
    {
        var neu = gewaehlt.Where(e => !ladung.IstGeladen || !ladung.Enthaelt(e.Id)).ToList();
        ladung.Laden(k.Name, akteur, zeit.GetUtcNow());
        if (!await speicher.VersuchenAsync(ct))
        {
            return Gleichzeitig;
        }

        var einsatzId = ladung.EinsatzId;
        foreach (var e in neu)
        {
            if (e.IstMarkierung)
            {
                var form = e.Art switch
                {
                    Konzeptelementart.Bereich => Lageform.Bereich,
                    Konzeptelementart.Linie => Lageform.Linie,
                    _ => Lageform.Punkt,
                };
                var m = await lage.MarkierungAsync(
                    einsatzId,
                    akteur,
                    new KonzeptmarkierungAnfrage(k.Id, e.Id, form, e.Name ?? string.Empty, e.Farbe, e.Symbol, e.Punkte, e.Art == Konzeptelementart.Posten ? e.SpezialrolleId : null),
                    ct);
                if (m.IstErfolg)
                {
                    ladung.ObjektHinzufuegen(e.Id, m.Wert, false);
                }

                if (akteur is null && e.BrauchtPerson)
                {
                    ladung.OffenHinzufuegen(e.Id);
                }
            }
            else if (e.Art == Konzeptelementart.Extern)
            {
                var p = e.Punkte.Count > 0 ? e.Punkte[0] : null;
                var x = await ablauf.ExterneAsync(einsatzId, akteur, new ExterneAnfrage(e.Name, e.Text, e.SpezialrolleId, e.Kuerzel, e.Farbe, p?[0], p?[1], e.VorlageId), ct);
                if (x.IstErfolg)
                {
                    ladung.ObjektHinzufuegen(e.Id, x.Wert, true);
                }
            }
            else if (akteur is { } person)
            {
                ladung.ObjektHinzufuegen(e.Id, Guid.Empty, false);
                await AusloesenAsync(einsatzId, e, person, ct);
            }
            else
            {
                ladung.OffenHinzufuegen(e.Id);
            }
        }

        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(
            einsatzId,
            akteur,
            "konzept_geladen",
            new Dictionary<string, string> { ["name"] = k.Name, ["anzahl"] = neu.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) },
            ct);
        await AuftraegeSendenAsync(einsatzId, ct);
        await einsaetze.GeaendertAsync(einsatzId, ct);
        return Result.Erfolg();
    }

    /// <summary>Nachricht an alle bzw. Nachbieten (nur durch eine Person, KZ-07).</summary>
    private async Task AusloesenAsync(Guid einsatzId, Konzeptelement e, Guid person, CancellationToken ct)
    {
        if (e.Art == Konzeptelementart.Nachricht && e.Text is { } text)
        {
            await ablauf.NachrichtAsync(einsatzId, person, text, ct);
        }
        else if (e.Art == Konzeptelementart.Nachbieten)
        {
            await ablauf.NachbietenAsync(person, einsatzId, e.Gruppen, ct);
        }
    }

    /// <summary>
    /// Aufträge der Posten an zugeteilte Teilnehmende senden, auch an später eintreffende (KZ-07): je Person
    /// höchstens einmal; der Versand wird zuerst vermerkt, damit gleichzeitige Abfragen nicht doppelt senden.
    /// </summary>
    private async Task AuftraegeSendenAsync(Guid einsatzId, CancellationToken ct)
    {
        var ladungen = (await speicher.LadungenAsync(einsatzId, ct)).Where(l => l.IstGeladen && l.Ausloeser is not null).ToList();
        if (ladungen.Count == 0)
        {
            return;
        }

        var konzepte = (await speicher.KonzepteAsync(ct)).ToDictionary(k => k.Id);
        var posten = ladungen
            .SelectMany(l => konzepte.TryGetValue(l.KonzeptId, out var k)
                ? k.Elemente.Where(e => e.Art == Konzeptelementart.Posten && (e.Personen.Count > 0 || e.Gruppen.Count > 0) && l.AuftragAktiv(e.Id)).Select(e => (Ladung: l, Element: e))
                : [])
            .ToList();
        if (posten.Count == 0)
        {
            return;
        }

        var kraefte = await system.EinsatzkraefteAsync(einsatzId, ct);
        var gruppen = posten.Any(p => p.Element.Gruppen.Count > 0)
            ? (await geraete.PersonenAsync(ct)).ToDictionary(p => p.KontoId, p => p.Gruppen)
            : [];
        var senden = new List<(Konzeptladung Ladung, Konzeptelement Element, Guid KontoId)>();
        foreach (var (l, e) in posten)
        {
            foreach (var kraft in kraefte)
            {
                var zugeteilt = e.Personen.Contains(kraft.KontoId) || (gruppen.TryGetValue(kraft.KontoId, out var g) && g.Any(e.Gruppen.Contains));
                if (zugeteilt && !l.IstGesendet(e.Id, kraft.KontoId) && !l.IstGesendet(e.Id, Guid.Empty))
                {
                    l.Senden(e.Id, kraft.KontoId);
                    senden.Add((l, e, kraft.KontoId));
                }
            }
        }

        if (senden.Count == 0 || !await speicher.VersuchenAsync(ct))
        {
            return;
        }

        foreach (var (l, e, konto) in senden)
        {
            var absender = l.Ausloeser!.Value;
            if (e.RolleSetzen && e.SpezialrolleId is { } rolle)
            {
                await ablauf.RolleSetzenAsync(einsatzId, absender, konto, rolle, ct);
            }

            var p = e.Punkte.Count > 0 ? e.Punkte[0] : null;
            var text = Auftragstext(e);
            if (text.Length > 0)
            {
                await ablauf.NachrichtAnAsync(einsatzId, absender, text, [konto], p?[0], p?[1], ct);
            }
        }
    }

    private async Task<EinsatzkonzepteDto> StandAsync(Lauf lauf, CancellationToken ct)
    {
        var ladungen = (await speicher.LadungenAsync(lauf.Einsatz.Id, ct)).ToDictionary(l => l.KonzeptId);
        var pls = lauf.Einsatz.Leitung ? await orte.PlsAsync(lauf.Einsatz.Id, ct) : [];
        var alle = (await speicher.KonzepteAsync(ct)).ToDictionary(k => k.Id);
        var liste = new List<EinsatzkonzeptDto>();

        // Geladene Konzepte immer (auch wenn inzwischen deaktiviert), für die Leitung zusätzlich alle ladbaren.
        var ids = ladungen.Values.Where(l => l.IstGeladen).Select(l => l.KonzeptId).ToList();
        if (lauf.Einsatz.Leitung)
        {
            ids.AddRange(lauf.Konzepte.Where(k => Verhalten(lauf, k) != Konzeptverhalten.Aus).Select(k => k.Id));
        }

        foreach (var id in ids.Distinct())
        {
            if (!alle.TryGetValue(id, out var k))
            {
                continue;
            }

            var l = ladungen.GetValueOrDefault(id);
            liste.Add(new EinsatzkonzeptDto(
                k.Id,
                l?.IstGeladen == true ? l.Name : k.Name,
                k.Beschreibung,
                l is null ? "passend" : Konzeptabbildung.Zustand(l.Zustand),
                pls.Any(p => k.Trifft(p.Breite, p.Laenge)),
                l?.Anschluss == true,
                l?.Automatisch == true,
                l?.Zeit,
                k.Geltung == Geltung.Bereich ? "bereich" : "gewaesser",
                k.Bereich,
                k.Linien,
                k.Puffer,
                lauf.Einsatz.Leitung ? [.. k.Elemente.Select(Konzeptabbildung.Element)] : [],
                l?.IstGeladen == true ? [.. l.Objekte.Select(o => o.ElementId).Distinct()] : [],
                l?.IstGeladen == true ? l.Offen : []));
        }

        return new EinsatzkonzepteDto(lauf.Einsatz.Leitung, lauf.Anschluss, liste);
    }

    private sealed record Lauf(EinsatzZugriffDto Einsatz, Konzeptverhalten Typverhalten, bool Anschluss, IReadOnlyList<Konzept> Konzepte);
}
