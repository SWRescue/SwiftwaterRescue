using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Laufende und in den letzten 24 Stunden beendete Einsätze, die die Person sieht (EI-34, EI-35).</summary>
public sealed record EinsaetzeAbfrage(Guid Akteur);

public sealed class EinsaetzeAbfrageHandler(EinsatzDienst dienst) : IHandler<EinsaetzeAbfrage, IReadOnlyList<EinsatzKurzDto>>
{
    public async Task<Result<IReadOnlyList<EinsatzKurzDto>>> Handle(EinsaetzeAbfrage anfrage, CancellationToken ct)
    {
        var einsaetze = await dienst.Speicher.EinsaetzeAsync(dienst.Jetzt.AddHours(-24), ct);
        if (einsaetze.Count == 0)
        {
            return Result.Erfolg<IReadOnlyList<EinsatzKurzDto>>([]);
        }

        var teilnahmen = await dienst.Speicher.TeilnahmenAsync([.. einsaetze.Select(e => e.Id)], ct);
        var konfig = await dienst.KonfigurationAsync(ct);
        var rechte = await dienst.RechteAsync(anfrage.Akteur, ct);
        var meineGruppen = await dienst.GruppenVonAsync(anfrage.Akteur, ct);
        var zaehlende = konfig.Einrueckoptionen.Where(o => o.Zaehlt).Select(o => o.Id).ToHashSet();
        var liste = new List<EinsatzKurzDto>();
        foreach (var einsatz in einsaetze)
        {
            var eigene = teilnahmen.Where(t => t.EinsatzId == einsatz.Id).ToList();
            var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(einsatz.EinsatztypId, ct);
            var kontext = new EinsatzKontext(anfrage.Akteur, einsatz, typ, konfig, eigene, rechte, meineGruppen);
            if (!await dienst.SichtbarAsync(kontext, ct))
            {
                continue;
            }

            liste.Add(new EinsatzKurzDto(
                einsatz.Id,
                einsatz.EinsatztypId,
                einsatz.Typname,
                einsatz.Typfarbe,
                einsatz.Kategorie,
                einsatz.Meldung,
                einsatz.Alarmzeit,
                einsatz.Beendet,
                kontext.Teilnehmend,
                einsatz.IstAufgeboten(anfrage.Akteur, meineGruppen) || einsatz.AlleAufgeboten,
                eigene.Count(t => t.Aktiv && zaehlende.Contains(t.EinrueckoptionId))));
        }

        return liste.OrderBy(e => e.Beendet is not null).ThenByDescending(e => e.Alarmzeit).ToList();
    }
}

/// <summary>Was die Person beim Start eines Typs aufbieten kann (EI-14, EI-15, EI-21, EI-23, EI-28).</summary>
public sealed record AufgebotOptionenAbfrage(Guid Akteur, Guid EinsatztypId);

public sealed class AufgebotOptionenAbfrageHandler(EinsatzDienst dienst) : IHandler<AufgebotOptionenAbfrage, AufgebotOptionenDto>
{
    public async Task<Result<AufgebotOptionenDto>> Handle(AufgebotOptionenAbfrage anfrage, CancellationToken ct)
    {
        var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(anfrage.EinsatztypId, ct);
        if (typ is not { Aktiv: true } || !await dienst.Einsatzkonfiguration.DarfStartenAsync(anfrage.Akteur, typ.Id, ct))
        {
            return Fehler.Verboten("einsatz.start_verboten", "Diesen Einsatztyp darfst du nicht starten.");
        }

        var recht = await dienst.AufgebotsrechtAsync(anfrage.Akteur, ct);
        var aufbietbar = await dienst.AufbietbareGruppenAsync(typ, ct);
        var erlaubt = aufbietbar.Where(g => recht.Alle || recht.Gruppen.Contains(g.Id)).ToList();
        var mitglieder = await dienst.MitgliederAsync(ct);
        var aktive = mitglieder.Select(m => m.KontoId).ToHashSet();
        var personenIds = aufbietbar.SelectMany(g => g.Mitglieder).Where(aktive.Contains).Distinct().ToList();
        var staende = (await dienst.Verfuegbarkeit.StaendeAsync([.. personenIds], ct)).ToDictionary(s => s.KontoId);

        var gruppen = erlaubt.Select(g =>
        {
            var aktiveMitglieder = g.Mitglieder.Where(aktive.Contains).ToList();
            return new AufgebotGruppeDto(g.Id, g.Name, g.Farbe, typ.GruppenVorauswahl.Contains(g.Id), aktiveMitglieder.Count, aktiveMitglieder.Count(m => staende.TryGetValue(m, out var s) && s.Einsatzfaehig));
        }).ToList();

        IReadOnlyList<AufgebotPersonDto> personen = typ.Einzelpersonen
            ? [.. mitglieder.Where(m => personenIds.Contains(m.KontoId))
                .OrderBy(m => m.Name, StringComparer.CurrentCulture)
                .Select(m => staende.TryGetValue(m.KontoId, out var s)
                    ? new AufgebotPersonDto(m.KontoId, m.Name, s.Einsatzfaehig, s.Grund, s.Bis)
                    : new AufgebotPersonDto(m.KontoId, m.Name, true, null, null))]
            : [];

        IReadOnlyList<BezugDto> bezuege = [];
        if (typ.Bezug != "Kein")
        {
            var einsaetze = await dienst.Speicher.EinsaetzeAsync(dienst.Jetzt.AddDays(-30), ct);
            bezuege = [.. einsaetze.Where(e => !e.Laeuft).OrderByDescending(e => e.Alarmzeit).Select(e => new BezugDto(e.Id, e.Typname, e.Meldung, e.Alarmzeit))];
        }

        return new AufgebotOptionenDto(gruppen, personen, recht.Alle, bezuege, typ.Bezug);
    }
}

/// <summary>Ganze Lage eines Einsatzes (EI-25, EK-02, NA-04, RE-03).</summary>
public sealed record LageAbfrage(Guid Akteur, Guid EinsatzId);

public sealed class LageAbfrageHandler(EinsatzDienst dienst, Verbunddienst? verbund = null, Statusdienst? status = null, IDirektanruf? direktanruf = null) : IHandler<LageAbfrage, EinsatzLageDto>
{
    /// <summary>Funktion «Direktanruf» am Einsatztyp (EK-10).</summary>
    public const string FunktionDirektanruf = "call";

    public async Task<Result<EinsatzLageDto>> Handle(LageAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        var e = k.Einsatz;
        var mitglieder = await dienst.MitgliederAsync(ct);
        string Name(Guid id) => mitglieder.FirstOrDefault(m => m.KontoId == id)?.Name ?? "?";

        var kategorie = e.Kategorie;
        var optionen = k.Konfig.Einrueckoptionen.Where(o => o.Kategorie == kategorie)
            .Select(o => new OptionImEinsatzDto(o.Id, o.Name, o.StandortTeilen, o.Leitungsrechte, o.Zaehlt, o.Aktiv)).ToList();
        var rollen = k.Konfig.Spezialrollen.Where(r => r.Kategorie == kategorie)
            .Select(r => new RolleImEinsatzDto(r.Id, r.Name, r.Farbe, r.Leitung, r.Aktiv, r.Posten)).ToList();

        var andere = k.Teilnehmend ? null : (await dienst.Speicher.AktiveTeilnahmenAsync(k.Akteur, ct)).FirstOrDefault(t => t.EinsatzId != e.Id)?.EinsatzId;
        var lesestand = await dienst.Speicher.LesestandAsync(e.Id, k.Akteur, ct);
        var ich = new IchImEinsatzDto(k.Teilnehmend, k.Ich?.Aktiv == true ? k.Ich.EinrueckoptionId : null, k.Ich?.Aktiv == true ? k.Ich.SpezialrolleId : null, k.Leitung, k.DarfNachrichtenSenden, k.DarfNachrichtenLesen, andere, lesestand?.GelesenBis, k.Akteur);

        var statusAn = status is not null && k.FunktionAn(Statusdienst.Funktion);

        // EK-10: Nummern nur mit Funktion «call», Freigabe der Organisation und eigener Teilnahme
        var regel = direktanruf is not null && k.FunktionAn(FunktionDirektanruf) && k.Teilnehmend ? await direktanruf.RegelAsync(ct) : null;
        var nummern = regel is { Anzeigen: true } && (!regel.NurLeitung || k.Leitung) ? await direktanruf!.NummernAsync(ct) : null;
        var kraefte = k.Aktive.OrderBy(t => t.Angenommen)
            .Select(t =>
            {
                var (code, ziel) = statusAn ? Statusdienst.Anzeige(t, k.Leitung, t.KontoId == k.Akteur) : (null, null);
                return new EinsatzkraftDto(t.KontoId, Name(t.KontoId), t.EinrueckoptionId, t.SpezialrolleId, t.Angenommen, k.IstLeitung(t.KontoId), t.Breite, t.Laenge, t.StandortZeit,
                    code, statusAn ? t.StatusSeit : null, ziel, statusAn && code == "travel" ? t.Eta : null, statusAn && code == "travel" ? t.EtaQuelle : null,
                    nummern is not null && t.KontoId != k.Akteur ? nummern.GetValueOrDefault(t.KontoId) : null);
            })
            .ToList();
        var statusliste = statusAn ? await status!.ListeAsync(e.EinsatztypId, ct) : null;

        IReadOnlyList<ExterneDto> externe = k.FunktionAn(EinsatzDienst.FunktionExterne)
            ? [.. (await dienst.Speicher.ExterneAsync(e.Id, ct)).Where(x => !x.Entfernt).Select(Abbildung.AlsDto)]
            : [];
        IReadOnlyList<RettlingDto> rettlinge = k.FunktionAn(EinsatzDienst.FunktionRettlinge)
            ? [.. (await dienst.Speicher.RettlingeAsync(e.Id, ct)).Where(r => !r.Entfernt).OrderBy(r => r.Nummer).Select(Abbildung.AlsDto)]
            : [];
        IReadOnlyList<NachrichtDto> nachrichten = k.FunktionAn(EinsatzDienst.FunktionNachrichten) && k.DarfNachrichtenLesen
            ? [.. (await dienst.Speicher.NachrichtenAsync(e.Id, ct)).OrderBy(n => n.Zeit).Select(n => n.AlsDto(Name(n.KontoId), k.Akteur))]
            : [];

        var gemeinsam = verbund is null ? null : await verbund.LageAsync(k, ct);
        return new EinsatzLageDto(e.AlsDto(Name(e.GestartetVon)), k.Funktionen, ich, optionen, rollen, kraefte, externe, rettlinge, nachrichten, gemeinsam, statusliste, nummern is not null && regel!.Anrufen);
    }
}

/// <summary>Einsatzlog für Teilnehmende und die Leitung «Jeden Einsatz leiten».</summary>
public sealed record EinsatzlogAbfrage(Guid Akteur, Guid EinsatzId);

public sealed class EinsatzlogAbfrageHandler(EinsatzDienst dienst) : IHandler<EinsatzlogAbfrage, IReadOnlyList<EinsatzlogDto>>
{
    public async Task<Result<IReadOnlyList<EinsatzlogDto>>> Handle(EinsatzlogAbfrage anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (k.Ich is null && !k.Rechte.Rechte.Contains(Swiftwater.Identitaet.Contracts.Rechte.JedenEinsatzLeiten))
        {
            return EinsatzDienst.KeineTeilnahme;
        }

        var namen = await dienst.NamenAsync(k.Einsatz.Id, await dienst.Speicher.TeilnahmenAsync([k.Einsatz.Id], ct), ct);
        var log = await dienst.LogMitNachrichtenAsync(k.Einsatz.Id, namen, null, ct);

        // LO-07: Mit der Stufe «Anzeige» zeigt auch die Verwaltung nur Bezeichnungen
        return k.Einsatz.IstAnonymisiert(Anonymisierungsstufen.Anzeige)
            ? [.. log.Select((await Pseudonyme.FuerAsync(dienst, Guid.Empty, k.Einsatz.Id, ct)).Log)]
            : log;
    }
}

internal static class Abbildung
{
    public static EinsatzDto AlsDto(this Einsatz e, string gestartetVonName) =>
        new(e.Id, e.EinsatztypId, e.Typname, e.Typfarbe, e.Kategorie, e.Meldung, e.Alarmzeit, e.Gestartet, e.GestartetVon, gestartetVonName, e.Beendet, e.BezugId, e.AlleAufgeboten, e.BeitrittFuerAlle, e.Gruppen, e.Personen, e.Aufzeichnung);

    public static ExterneDto AlsDto(Externe x) => new(x.Id, x.Name, x.Beschreibung, x.SpezialrolleId, x.Kuerzel, x.Farbe, x.Breite, x.Laenge);

    public static RettlingDto AlsDto(Rettling r) => new(r.Id, r.Nummer, r.Name, r.Beschreibung, r.Stand, r.Breite, r.Laenge, r.Gerettet);

    public static NachrichtDto AlsDto(this Nachricht n, string name, Guid leser) =>
        new(n.Id, n.KontoId, name, n.Text, n.Empfaenger, n.Zeit, n.Empfaenger.Contains(leser), n.Breite, n.Laenge);
}
