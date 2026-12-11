using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>
/// Start ohne Person (EM-04): Alarmstufe, Aufzeichnung und Helikopter gemäss Einsatztyp, Aufgebot = beim Typ
/// aufbietbare Gruppen oder eine Auswahl davon, Abwesende werden nicht alarmiert. Im Log «System» mit Quelle.
/// </summary>
public sealed class Systemstarter(EinsatzDienst dienst) : ISystemstart
{
    public async Task<Guid?> LaufenderEinsatzAsync(Guid einsatztypId, CancellationToken ct) =>
        (await dienst.Speicher.EinsaetzeAsync(dienst.Jetzt, ct)).FirstOrDefault(e => e.Laeuft && e.EinsatztypId == einsatztypId)?.Id;

    public async Task<Result<Guid>> StartenAsync(Systemstart start, CancellationToken ct)
    {
        var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(start.EinsatztypId, ct);
        if (typ is not { Aktiv: true })
        {
            return Fehler.NichtGefunden("einsatz.typ_unbekannt", "Diesen Einsatztyp gibt es nicht.");
        }

        var aufbietbar = await dienst.AufbietbareGruppenAsync(typ, ct);
        var gruppen = start.Gruppen.Where(g => aufbietbar.Any(a => a.Id == g)).Distinct().ToList();
        var alle = gruppen.Count == 0;
        var neu = Einsatz.Starten(new EinsatzStart(
            typ.Id, typ.Name, typ.Farbe, typ.Kategorie, start.Meldung, start.Alarmzeit is { } a && a > dienst.Jetzt.AddHours(-24) && a <= dienst.Jetzt ? a : null,
            dienst.Jetzt, Guid.Empty, gruppen, [], alle, null, Aufzeichnen: typ.Aufzeichnung));
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        var einsatz = neu.Wert;
        dienst.Speicher.Hinzufuegen(einsatz);
        dienst.Loggen(einsatz.Id, null, "start", new Dictionary<string, string>
        {
            ["typ"] = typ.Name,
            ["meldung"] = einsatz.Meldung,
            ["alarmzeit"] = einsatz.Alarmzeit.ToString("O"),
            ["gruppen"] = string.Join(", ", aufbietbar.Where(g => einsatz.Gruppen.Contains(g.Id)).Select(g => g.Name)),
            ["alle"] = einsatz.AlleAufgeboten ? "1" : "0",
            ["bezug"] = string.Empty,
            ["system"] = start.Quelle.Length > 200 ? start.Quelle[..200] : start.Quelle,
        });
        Aufzeichnen.BeimStart(dienst, einsatz, null);
        await dienst.Speicher.SpeichernAsync(ct);
        await EinsatzStartenHandler.AlarmierenAsync(dienst, einsatz, typ, null, Guid.Empty, ct);
        await dienst.Meldungen.GeaendertAsync(einsatz.Id, ct);
        return einsatz.Id;
    }

    public async Task<SystemEinsatzDto?> EinsatzAsync(Guid einsatzId, CancellationToken ct)
    {
        if (await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { } e)
        {
            return null;
        }

        var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(e.EinsatztypId, ct);
        var konfig = await dienst.KonfigurationAsync(ct);
        return new SystemEinsatzDto(e.Id, e.EinsatztypId, e.Typname, e.Laeuft, e.Alarmzeit, [.. konfig.Funktionen.Where(f => typ?.FunktionenAus.Contains(f) != true)]);
    }

    public async Task<IReadOnlyList<EinsatzkraftStandDto>> EinsatzkraefteAsync(Guid einsatzId, CancellationToken ct)
    {
        if (await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { } e)
        {
            return [];
        }

        var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(e.EinsatztypId, ct);
        var konfig = await dienst.KonfigurationAsync(ct);
        var k = new EinsatzKontext(Guid.Empty, e, typ, konfig, await dienst.Speicher.TeilnahmenAsync([e.Id], ct), new Identitaet.Contracts.Berechtigung(false, false, false, new HashSet<string>()), []);
        var namen = (await dienst.MitgliederAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
        return [.. k.Aktive.Select(t => new EinsatzkraftStandDto(
            t.KontoId, namen.GetValueOrDefault(t.KontoId, "?"), k.IstLeitung(t.KontoId), t.EinrueckoptionId, t.SpezialrolleId,
            konfig.Einrueckoptionen.FirstOrDefault(o => o.Id == t.EinrueckoptionId)?.StandortTeilen == true,
            t.Breite, t.Laenge, t.StandortZeit, t.StandortManuell))];
    }
}

/// <summary>Probealarm und stiller Test (ER-03, ER-05).</summary>
public sealed class Geraeteversand(EinsatzDienst dienst) : IGeraeteversand
{
    public async Task<bool> ScharfLaeuftAsync(CancellationToken ct) =>
        (await dienst.Speicher.EinsaetzeAsync(dienst.Jetzt, ct)).Any(e => e.Laeuft && e.Kategorie == "Primaer");

    public async Task<int> ProbealarmAsync(IReadOnlyList<Guid> gruppen, string stufe, CancellationToken ct)
    {
        var aktive = (await dienst.MitgliederAsync(ct)).Select(m => m.KontoId).ToHashSet();
        var konten = gruppen.Count == 0
            ? aktive.ToList()
            : (await dienst.GruppenAsync(ct)).Where(g => gruppen.Contains(g.Id)).SelectMany(g => g.Mitglieder).Where(aktive.Contains).Distinct().ToList();
        var staende = await dienst.Verfuegbarkeit.StaendeAsync(konten, ct);
        var empfaenger = konten.Where(k => staende.FirstOrDefault(s => s.KontoId == k) is not { Einsatzfaehig: false }).ToList();
        if (empfaenger.Count > 0)
        {
            await dienst.Meldungen.SendenAsync(empfaenger, new MeldungDto("probe", string.Empty, null, stufe, "Probealarm", stufe, null, null), push: true, ct);
        }

        return empfaenger.Count;
    }

    public Task StillerTestAsync(IReadOnlyCollection<Guid> konten, Guid kennung, CancellationToken ct) =>
        dienst.Meldungen.StillAsync(konten, new MeldungDto("stilltest", string.Empty, null, "Keine", string.Empty, kennung.ToString(), null, null), ct);

    public Task HinweisAsync(IReadOnlyCollection<Guid> konten, string art, string titel, string text, CancellationToken ct) =>
        konten.Count == 0
            ? Task.CompletedTask
            : dienst.Meldungen.SendenAsync(konten, new MeldungDto(art, string.Empty, null, "Leise", titel, text, null, null), push: true, ct);

    public async Task<IReadOnlyList<PersonGruppenDto>> PersonenAsync(CancellationToken ct)
    {
        var gruppen = await dienst.GruppenAsync(ct);
        return [.. (await dienst.MitgliederAsync(ct)).OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(m => new PersonGruppenDto(m.KontoId, m.Name, [.. gruppen.Where(g => g.Mitglieder.Contains(m.KontoId)).Select(g => g.Id)]))];
    }
}

/// <summary>
/// Start aus einer Planung (UE-01, UE-04, UE-05): Typ mit «Planungen erlaubt», Aufgebot der Planung (nur beim Typ
/// aufbietbare Gruppen, aktive Personen), Alarm ohne Übungsleitung. Die Rechte prüft das Modul Planungen.
/// </summary>
public sealed class Planungsstarter(EinsatzDienst dienst, Verbunddienst? verbund = null) : IPlanungsstart
{
    public async Task<IReadOnlyList<PartnerAufgebotDto>> PartnerAsync(Guid einsatztypId, CancellationToken ct) =>
        verbund is null ? [] : await verbund.OptionenAsync(einsatztypId, true, ct);

    public async Task<Result<Guid>> StartenAsync(Planungsstart start, CancellationToken ct)
    {
        var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(start.EinsatztypId, ct);
        if (typ is not { Aktiv: true, Planungen: true })
        {
            return Fehler.Validierung("einsatz.typ_ohne_planungen", "Dieser Einsatztyp erlaubt keine Planungen.");
        }

        var aufbietbar = await dienst.AufbietbareGruppenAsync(typ, ct);
        var aktive = (await dienst.MitgliederAsync(ct)).Select(m => m.KontoId).ToHashSet();
        var gruppen = start.Gruppen.Where(g => aufbietbar.Any(a => a.Id == g)).Distinct().ToList();
        var personen = start.Personen.Where(aktive.Contains).Distinct().ToList();
        var neu = Einsatz.Starten(new EinsatzStart(
            typ.Id, typ.Name, typ.Farbe, typ.Kategorie, start.Meldung, null, dienst.Jetzt, start.Akteur,
            gruppen, personen, start.Alle, null, start.Uebungsleitung, start.PlanungId, typ.Aufzeichnung));
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        var einsatz = neu.Wert;
        dienst.Speicher.Hinzufuegen(einsatz);
        dienst.Loggen(einsatz.Id, start.Akteur, "start", new Dictionary<string, string>
        {
            ["typ"] = typ.Name,
            ["meldung"] = einsatz.Meldung,
            ["alarmzeit"] = einsatz.Alarmzeit.ToString("O"),
            ["gruppen"] = string.Join(", ", aufbietbar.Where(g => einsatz.Gruppen.Contains(g.Id)).Select(g => g.Name)),
            ["alle"] = einsatz.AlleAufgeboten ? "1" : "0",
            ["bezug"] = string.Empty,
            ["planung"] = start.Titel,
        });
        Aufzeichnen.BeimStart(dienst, einsatz, start.Akteur);

        // OE-05: Der Link der Planung gilt ab jetzt für den Einsatz.
        if (await dienst.Speicher.OeffentlicherLinkVonPlanungAsync(start.PlanungId, ct) is { } link)
        {
            link.AnEinsatz(einsatz.Id);
            dienst.Loggen(einsatz.Id, start.Akteur, "oeffentlich_ein", new Dictionary<string, string> { ["anonym"] = link.Anonym ? "1" : "0", ["log"] = link.Log ? "1" : "0" });
        }

        await dienst.Speicher.SpeichernAsync(ct);
        await EinsatzStartenHandler.AlarmierenAsync(dienst, einsatz, typ, null, start.Akteur, ct);

        // PO-10: gemeinsame Übung – Partner aufbieten; ein nicht erreichbarer Partner hält den Start nicht auf
        if (verbund is not null && start.Partner is { Count: > 0 } partner)
        {
            await verbund.AufbietenAsync(einsatz, start.Akteur, partner, ct);
        }

        await dienst.Meldungen.GeaendertAsync(einsatz.Id, ct);
        return einsatz.Id;
    }
}
