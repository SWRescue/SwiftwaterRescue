using System.Text.Json;
using System.Text.Json.Nodes;
using Swiftwater.Assistent.Contracts;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>
/// Daten der Ansichten für den AI-Assistenten (AI-02): Lage, Einsatzlog, After Action Review und Statistik. Die
/// Rechte gelten wie in der Ansicht selbst. Beschreibungen von Rettlingen gehen nie mit; die Namen der Personen
/// liefert die Quelle, damit der Assistent sie je Einsatztyp ersetzen kann (AI-05).
/// </summary>
public sealed class Assistentquelle(
    EinsatzDienst dienst,
    ILagestand lage,
    IHandler<EinsatzstatistikAbfrage, EinsatzstatistikDto> statistik) : IAssistentquelle
{
    internal const int LogLage = 40;
    internal const int LogMax = 400;

    private static readonly JsonSerializerOptions Optionen = new(JsonSerializerDefaults.Web);

    private static readonly Fehler KeinRecht = Fehler.Verboten("assistent.kein_recht", "Diese Daten darfst du nicht sehen.");

    public IReadOnlyList<string> Funktionen { get; } = [Assistentfunktionen.Lage, Assistentfunktionen.Log, Assistentfunktionen.Review, Assistentfunktionen.Statistik];

    public async Task<Assistenteinsatz?> EinsatzAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            // Eigene beendete Einsätze und die Verwaltung sehen den Einsatz ohne die Regeln der Einsatz-App
            return await dienst.Speicher.EinsatzAsync(einsatzId, ct) is { } e && await VerwaltungOderEigenAsync(akteur, e.Id, ct)
                ? new Assistenteinsatz(e.EinsatztypId.ToString(), null)
                : null;
        }

        var k = geladen.Wert;
        return new Assistenteinsatz(k.Einsatz.EinsatztypId.ToString(), k.Einsatz.Laeuft && k.Ich is { Aktiv: true } ich ? ich.SpezialrolleId : null);
    }

    public Task<Result<Assistentdaten>> DatenAsync(Assistentkontext kontext, CancellationToken ct) => kontext.Funktion switch
    {
        Assistentfunktionen.Lage => LageAsync(kontext, ct),
        Assistentfunktionen.Log => LogAsync(kontext, ct),
        Assistentfunktionen.Review => ReviewAsync(kontext, ct),
        Assistentfunktionen.Statistik => StatistikAsync(kontext, ct),
        _ => Task.FromResult<Result<Assistentdaten>>(Fehler.NichtGefunden("assistent.nicht_verfuegbar", "Diese Funktion ist noch nicht verfügbar.")),
    };

    /// <summary>Lage eines Einsatzes: Teilnehmende, Einsatzleitung und Übungsleitung.</summary>
    private async Task<Result<Assistentdaten>> LageAsync(Assistentkontext kontext, CancellationToken ct)
    {
        if (kontext.EinsatzId is not { } id)
        {
            return Fehler.Validierung("assistent.einsatz", "Ohne Einsatz.");
        }

        var geladen = await dienst.LadenAsync(kontext.Akteur, id, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var k = geladen.Wert;
        if (!k.Teilnehmend && !k.Leitung && !k.Einsatz.Uebungsleitung.Contains(kontext.Akteur))
        {
            return EinsatzDienst.KeineTeilnahme;
        }

        var e = k.Einsatz;
        var namen = await dienst.NamenAsync(e.Id, k.Teilnahmen, ct);
        var stand = await lage.StandAsync(e.Id, ct);
        var rettlinge = (await dienst.Speicher.RettlingeAsync(e.Id, ct)).Where(r => !r.Entfernt).OrderBy(r => r.Nummer).ToList();
        var externe = (await dienst.Speicher.ExterneAsync(e.Id, ct)).Where(x => !x.Entfernt).ToList();
        var log = await dienst.LogMitNachrichtenAsync(e.Id, namen, "?", ct);
        string Rolle(Guid? r) => k.Konfig.Spezialrollen.FirstOrDefault(s => s.Id == r)?.Name ?? string.Empty;
        string Option(Guid o) => k.Konfig.Einrueckoptionen.FirstOrDefault(x => x.Id == o)?.Name ?? string.Empty;

        var daten = new
        {
            einsatz = Kopf(e),
            jetzt = dienst.Jetzt,
            pls = stand.Pls,
            fliessgeschwindigkeitMs = stand.Fliessgeschwindigkeit,
            einsatzkraefte = k.Aktive.Select(t => new
            {
                name = namen.GetValueOrDefault(t.KontoId, "?"),
                spezialrolle = Rolle(t.SpezialrolleId),
                einrueckoption = Option(t.EinrueckoptionId),
                leitung = k.IstLeitung(t.KontoId),
                angenommen = t.Angenommen,
                breite = t.Breite,
                laenge = t.Laenge,
            }),
            externe = externe.Select(x => new { name = x.Name, spezialrolle = Rolle(x.SpezialrolleId), breite = x.Breite, laenge = x.Laenge }),
            rettlinge = rettlinge.Select(r => new
            {
                nummer = r.Nummer,
                name = r.Name,
                gerettet = r.Gerettet,
                pls = stand.RettlingPls.FirstOrDefault(p => p.RettlingId == r.Id) is { } p ? new { breite = p.Breite, laenge = p.Laenge, zeit = p.Zeit } : null,
                breite = r.Breite,
                laenge = r.Laenge,
            }),
            markierungen = stand.Markierungen.Select(m => new
            {
                name = m.Name,
                form = m.Form.ToString(),
                breite = m.Punkte.Count > 0 && m.Punkte[0].Length > 1 ? m.Punkte[0][0] : (double?)null,
                laenge = m.Punkte.Count > 0 && m.Punkte[0].Length > 1 ? m.Punkte[0][1] : (double?)null,
                auftragFuer = m.AuftragRolleId is { } a ? Rolle(a) : null,
            }),
            log = Log(log.TakeLast(LogLage)),
        };
        var alleNamen = Echte(namen, e.Id, k.Teilnahmen).Concat(rettlinge.Select(r => r.Name ?? string.Empty)).Concat(externe.Select(x => x.Name)).ToList();
        return new Assistentdaten(
            e.EinsatztypId.ToString(),
            e.Laeuft && k.Ich is { Aktiv: true } ich ? ich.SpezialrolleId : null,
            Objekt(daten),
            alleNamen);
    }

    /// <summary>Einsatzlog: wie die Ansicht im Einsatz, unter «Meine Einsätze» oder in der Verwaltung (Auswerten bzw. Reviews).</summary>
    private async Task<Result<Assistentdaten>> LogAsync(Assistentkontext kontext, CancellationToken ct)
    {
        if (kontext.EinsatzId is not { } id)
        {
            return Fehler.Validierung("assistent.einsatz", "Ohne Einsatz.");
        }

        Einsatz e;
        Guid? spezialrolle = null;
        Pseudonyme? anonym = null;
        if (kontext.Meine)
        {
            var zugriff = await MeinZugriff.PruefenAsync(dienst, kontext.Akteur, id, Einsichtsknopf.Log, ct);
            if (!zugriff.IstErfolg)
            {
                return zugriff.Fehler!;
            }

            (e, anonym) = zugriff.Wert;
        }
        else
        {
            var geladen = await dienst.LadenAsync(kontext.Akteur, id, ct);
            if (geladen.IstErfolg && (geladen.Wert.Ich is not null || geladen.Wert.Rechte.Rechte.Contains(Rechte.JedenEinsatzLeiten)))
            {
                e = geladen.Wert.Einsatz;
                spezialrolle = e.Laeuft && geladen.Wert.Ich is { Aktiv: true } ich ? ich.SpezialrolleId : null;
            }
            else if (await dienst.Speicher.EinsatzAsync(id, ct) is { Laeuft: false } beendet && await VerwaltungAsync(kontext.Akteur, ct))
            {
                e = beendet;
            }
            else
            {
                return geladen.IstErfolg ? EinsatzDienst.KeineTeilnahme : geladen.Fehler!;
            }

            if (e.IstAnonymisiert(Anonymisierungsstufen.Anzeige))
            {
                anonym = await Pseudonyme.FuerAsync(dienst, Guid.Empty, e.Id, ct);
            }
        }

        var teilnahmen = await dienst.Speicher.TeilnahmenAsync([e.Id], ct);
        var namen = await dienst.NamenAsync(e.Id, teilnahmen, ct);
        var log = await dienst.LogMitNachrichtenAsync(e.Id, namen, "?", ct);
        var eintraege = anonym is null ? log : [.. log.Select(anonym.Log)];
        var daten = new { einsatz = Kopf(e, anonym), log = Log(eintraege.TakeLast(LogMax)), gekuerzt = eintraege.Count > LogMax };
        return new Assistentdaten(e.EinsatztypId.ToString(), spezialrolle, Objekt(daten), anonym is null ? [.. Echte(namen, e.Id, teilnahmen)] : []);
    }

    /// <summary>Entwürfe für die leeren Textfelder des After Action Reviews; Recht «After Action Reviews erstellen».</summary>
    private async Task<Result<Assistentdaten>> ReviewAsync(Assistentkontext kontext, CancellationToken ct)
    {
        if (kontext.EinsatzId is not { } id)
        {
            return Fehler.Validierung("assistent.einsatz", "Ohne Einsatz.");
        }

        if (!await Reviewhilfe.HatAsync(dienst, kontext.Akteur, Rechte.ReviewsErstellen, ct))
        {
            return KeinRecht;
        }

        var geladen = await Reviewhilfe.BearbeitbarAsync(dienst, id, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var (e, r) = geladen.Wert;
        var einrichtung = await Reviewhilfe.EinrichtungAsync(dienst, ct);
        var anonym = e.IstAnonymisiert(Anonymisierungsstufen.Anzeige) ? await Pseudonyme.FuerAsync(dienst, Guid.Empty, e.Id, ct) : null;
        var dto = await Reviewhilfe.DtoAsync(dienst, e, r, einrichtung, anonym, true, false, ct);
        var werte = dto.Werte;
        var felder = dto.Einrichtung.Felder
            .Where(f => f.Id is not null && f.Art is "text" or "area" && string.IsNullOrWhiteSpace(werte.GetValueOrDefault(f.Id!)))
            .Select(f => new Assistentfeld(f.Id!, f.Bezeichnung, f.Hinweis))
            .ToList();
        var log = await Reviewhilfe.LogAsync(dienst, e.Id, anonym, ct);
        var daten = new
        {
            einsatz = new { typ = dto.Typname, meldung = dto.Meldung, alarmzeit = dto.Alarmzeit, beendet = dto.Beendet, uebung = dto.Uebung },
            ausgefuellt = dto.Einrichtung.Felder.Where(f => f.Id is not null && !string.IsNullOrWhiteSpace(werte.GetValueOrDefault(f.Id!)))
                .Select(f => new { feld = f.Bezeichnung, wert = werte[f.Id!] }),
            einsatzkraefte = dto.Einsatzkraefte,
            rettlinge = dto.Rettlinge.Select(x => new { name = x.Name, gerettet = x.Zeit }),
            externe = dto.Externe.Select(x => x.Name),
            tabellen = dto.Tabellen,
            log = Log(log.TakeLast(LogMax)),
        };
        var namen = anonym is null
            ? dto.Einsatzkraefte.Select(p => p.Name).Concat(dto.Rettlinge.Select(x => x.Name)).Concat(dto.Externe.Select(x => x.Name))
                .Concat((await dienst.NamenAsync(e.Id, await dienst.Speicher.TeilnahmenAsync([e.Id], ct), ct)).Values).ToList()
            : [];
        return new Assistentdaten(e.EinsatztypId.ToString(), null, Objekt(daten), namen, felder);
    }

    /// <summary>Statistik der letzten zwölf Monate; Recht «Alle Einsätze auswerten», Bereich Verwaltung.</summary>
    private async Task<Result<Assistentdaten>> StatistikAsync(Assistentkontext kontext, CancellationToken ct)
    {
        if (!await Reviewhilfe.HatAsync(dienst, kontext.Akteur, Rechte.AlleEinsaetzeAuswerten, ct))
        {
            return KeinRecht;
        }

        var bis = dienst.Jetzt;
        var r = await statistik.Handle(new EinsatzstatistikAbfrage(new StatistikFilter(bis.AddYears(-1), bis, null, null, null)), ct);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        var daten = new { zeitraum = new { von = bis.AddYears(-1), bis }, statistik = r.Wert };
        var namen = (await dienst.MitgliederAsync(ct)).Select(m => m.Name).ToList();
        return new Assistentdaten(Assistentbereiche.Verwaltung, null, Objekt(daten), namen);
    }

    private async Task<bool> VerwaltungAsync(Guid akteur, CancellationToken ct)
    {
        var rechte = await dienst.RechteAsync(akteur, ct);
        return rechte.Hat(Rechte.AlleEinsaetzeAuswerten) || rechte.Hat(Rechte.ReviewsErstellen) || rechte.Hat(Rechte.ReviewsFreigeben);
    }

    private async Task<bool> VerwaltungOderEigenAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
        await VerwaltungAsync(akteur, ct) || (await dienst.Speicher.TeilnahmenAsync([einsatzId], ct)).Any(t => t.KontoId == akteur);

    /// <summary>Namen ohne die Bezeichnungen der Pseudonyme («Person», «Einsatzkraft 1»).</summary>
    private static IEnumerable<string> Echte(IReadOnlyDictionary<Guid, string> namen, Guid einsatzId, IEnumerable<Teilnahme> teilnahmen)
    {
        var pseudonyme = Anonymisierungskontext.Bezeichnungen(einsatzId, teilnahmen).Select(b => b.Key).ToHashSet();
        return namen.Where(n => !pseudonyme.Contains(n.Key)).Select(n => n.Value);
    }

    private static object Kopf(Einsatz e, Pseudonyme? anonym = null) => new
    {
        typ = e.Typname,
        meldung = anonym?.Text(e.Meldung) ?? e.Meldung,
        alarmzeit = e.Alarmzeit,
        gestartet = e.Gestartet,
        beendet = e.Beendet,
        uebung = Statistik.IstUebung(e),
    };

    private static IEnumerable<object> Log(IEnumerable<EinsatzlogDto> log) =>
        log.Select(l => new { zeit = l.Zeit, person = l.Person, art = l.Art, daten = l.Daten.Where(d => d.Key is not ("konto" or "kontoId" or "beschreibung")).ToDictionary() });

    private static JsonObject Objekt(object daten) => JsonSerializer.SerializeToNode(daten, Optionen) as JsonObject ?? [];
}
