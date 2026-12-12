using System.Globalization;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Einsatz starten und alarmieren (EI-01, EI-02, EI-14, EI-27, EI-28).</summary>
public sealed record EinsatzStartenBefehl(Guid Akteur, EinsatzStartenAnfrage Daten);

public sealed class EinsatzStartenHandler(EinsatzDienst dienst, Verbunddienst? verbund = null) : IHandler<EinsatzStartenBefehl, EinsatzKurzDto>
{
    internal static readonly Result KeinePartner = Fehler.Validierung("einsatz.partner_ungueltig", "Partnerorganisationen sind nicht verfügbar.");

    public async Task<Result<EinsatzKurzDto>> Handle(EinsatzStartenBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(d.EinsatztypId, ct);
        if (typ is not { Aktiv: true } || !await dienst.Einsatzkonfiguration.DarfStartenAsync(anfrage.Akteur, typ.Id, ct))
        {
            return Fehler.Verboten("einsatz.start_verboten", "Diesen Einsatztyp darfst du nicht starten.");
        }

        var aufbietbar = await dienst.AufbietbareGruppenAsync(typ, ct);
        var hatGruppen = (await dienst.GruppenAsync(ct)).Count > 0;
        // EI-14: Starten kann nur, wer einer beim Typ aufbietbaren Gruppe angehört (auch die Systemadministration).
        if (hatGruppen && !aufbietbar.Any(g => g.Mitglieder.Contains(anfrage.Akteur)))
        {
            return Fehler.Verboten("einsatz.keine_aufbietbare_gruppe", "Starten kann nur, wer einer beim Einsatztyp aufbietbaren Einsatzgruppe angehört.");
        }

        var pruefung = await AufgebotPruefenAsync(dienst, anfrage.Akteur, typ, d.Gruppen ?? [], d.Personen ?? [], d.Alle, ct);
        if (!pruefung.IstErfolg)
        {
            return pruefung.Fehler;
        }

        var partner = d.Partner is { Count: > 0 } ? d.Partner : null;
        if (partner is not null)
        {
            var p = verbund is null ? KeinePartner : await verbund.PruefenAsync(anfrage.Akteur, partner, ct);
            if (!p.IstErfolg)
            {
                return p.Fehler;
            }
        }

        // PO-04: Nur Gruppen von Partnern gewählt, dann wird in der eigenen Organisation niemand alarmiert
        if (partner is null && (!hatGruppen || (d.Gruppen is null or { Count: 0 } && d.Personen is null or { Count: 0 })))
        {
            // Ohne Einsatzgruppen bzw. ohne Auswahl werden alle alarmiert (EI-14); die Auswahl ohne Recht ist oben abgelehnt.
            if (hatGruppen && !(await dienst.AufgebotsrechtAsync(anfrage.Akteur, ct)).Alle)
            {
                return Fehler.Validierung("einsatz.aufgebot_leer", "Wähle mindestens eine Einsatzgruppe.");
            }

            d = d with { Alle = true };
        }

        var bezug = await BezugPruefenAsync(typ, d.BezugId, ct);
        if (!bezug.IstErfolg)
        {
            return bezug.Fehler;
        }

        var start = Einsatz.Starten(new EinsatzStart(
            typ.Id, typ.Name, typ.Farbe, typ.Kategorie, d.Meldung, d.Alarmzeit, dienst.Jetzt, anfrage.Akteur,
            d.Gruppen ?? [], d.Personen ?? [], d.Alle, d.BezugId, Aufzeichnen: d.Aufzeichnen ?? typ.Aufzeichnung));
        if (!start.IstErfolg)
        {
            return start.Fehler;
        }

        var einsatz = start.Wert;
        dienst.Speicher.Hinzufuegen(einsatz);
        dienst.Loggen(einsatz.Id, anfrage.Akteur, "start", new Dictionary<string, string>
        {
            ["typ"] = typ.Name,
            ["meldung"] = einsatz.Meldung,
            ["alarmzeit"] = einsatz.Alarmzeit.ToString("O"),
            ["gruppen"] = string.Join(", ", aufbietbar.Where(g => einsatz.Gruppen.Contains(g.Id)).Select(g => g.Name)),
            ["alle"] = einsatz.AlleAufgeboten ? "1" : "0",
            ["bezug"] = d.BezugId?.ToString() ?? string.Empty,
        });
        Aufzeichnen.BeimStart(dienst, einsatz, anfrage.Akteur);
        await dienst.Speicher.SpeichernAsync(ct);

        await AlarmierenAsync(dienst, einsatz, typ, null, anfrage.Akteur, ct);
        if (partner is not null)
        {
            await verbund!.AufbietenAsync(einsatz, anfrage.Akteur, partner, ct);
        }

        await dienst.Meldungen.GeaendertAsync(einsatz.Id, ct);
        return new EinsatzKurzDto(einsatz.Id, einsatz.EinsatztypId, einsatz.Typname, einsatz.Typfarbe, einsatz.Kategorie, einsatz.Meldung, einsatz.Alarmzeit, null, false, true, 0);
    }

    private async Task<Result> BezugPruefenAsync(EinsatztypDto typ, Guid? bezugId, CancellationToken ct)
    {
        if (bezugId is null)
        {
            return typ.Bezug == "Pflicht"
                ? Fehler.Validierung("einsatz.bezug_fehlt", "Dieser Einsatztyp verlangt einen Bezug auf einen beendeten Einsatz.")
                : Result.Erfolg();
        }

        if (typ.Bezug == "Kein")
        {
            return Fehler.Validierung("einsatz.bezug_ungueltig", "Dieser Einsatztyp hat keinen Bezug.");
        }

        return await dienst.Speicher.EinsatzAsync(bezugId.Value, ct) is { Laeuft: false } bezug && bezug.Beendet >= dienst.Jetzt.AddDays(-30)
            ? Result.Erfolg()
            : Fehler.Validierung("einsatz.bezug_ungueltig", "Bezug nur auf einen beendeten Einsatz der letzten 30 Tage.");
    }

    /// <summary>EI-14, EI-15, EI-23: nur beim Typ aufbietbare Gruppen, die die Rollen der Person aufbieten dürfen.</summary>
    internal static async Task<Result> AufgebotPruefenAsync(EinsatzDienst dienst, Guid akteur, EinsatztypDto? typ, IReadOnlyList<Guid> gruppen, IReadOnlyList<Guid> personen, bool alle, CancellationToken ct)
    {
        var recht = await dienst.AufgebotsrechtAsync(akteur, ct);
        var aufbietbar = await dienst.AufbietbareGruppenAsync(typ, ct);
        if (alle && !recht.Alle)
        {
            return Fehler.Verboten("einsatz.aufgebot_verboten", "Alle aufbieten darfst du nicht.");
        }

        if (gruppen.Any(g => !aufbietbar.Any(a => a.Id == g) || !(recht.Alle || recht.Gruppen.Contains(g))))
        {
            return Fehler.Verboten("einsatz.aufgebot_verboten", "Mindestens eine dieser Einsatzgruppen darfst du nicht aufbieten.");
        }

        if (personen.Count > 0)
        {
            if (typ is not { Einzelpersonen: true })
            {
                return Fehler.Validierung("einsatz.einzelpersonen_aus", "Dieser Einsatztyp erlaubt keine Einzelpersonen.");
            }

            var erlaubt = aufbietbar.SelectMany(g => g.Mitglieder).ToHashSet();
            if (personen.Any(p => !erlaubt.Contains(p)))
            {
                return Fehler.Validierung("einsatz.person_nicht_aufbietbar", "Aufbieten lassen sich nur Mitglieder einer beim Typ aufbietbaren Gruppe.");
            }
        }

        return Result.Erfolg();
    }

    /// <summary>
    /// Alarm an die Aufgebotenen ohne die handelnde Person und ohne Abwesende (EI-19, EI-38). Die offene App zeigt ihn
    /// immer (EI-41), Push gibt es nur bei Primäreinsätzen und freien Ereignissen mit Alarmstufe (EI-27).
    /// </summary>
    internal static async Task AlarmierenAsync(EinsatzDienst dienst, Einsatz einsatz, EinsatztypDto typ, Aufgebot? nur, Guid akteur, CancellationToken ct)
    {
        // UE-04: Die Übungsleitung wird nicht alarmiert.
        var aufgebotene = (await dienst.AufgeboteneAsync(einsatz, typ, nur, ct)).Where(k => k != akteur && !einsatz.Uebungsleitung.Contains(k)).ToList();
        var staende = await dienst.Verfuegbarkeit.StaendeAsync(aufgebotene, ct);
        var empfaenger = aufgebotene.Where(k => staende.FirstOrDefault(s => s.KontoId == k) is not { Einsatzfaehig: false }).ToList();
        if (empfaenger.Count == 0)
        {
            return;
        }

        var stufe = einsatz.Kategorie == "Sekundaer" ? "Keine" : typ.Alarmstufe;
        var meldung = new MeldungDto("alarm", string.Empty, einsatz.Id, stufe, einsatz.Typname, einsatz.Meldung, einsatz.Typfarbe, typ.WirksamerTon);
        await dienst.Meldungen.SendenAsync(empfaenger, meldung, stufe != "Keine", ct);
    }
}

/// <summary>Annehmen mit Einrückoption oder Option wechseln (EI-04, EI-07, EI-36).</summary>
public sealed record AnnehmenBefehl(Guid Akteur, Guid EinsatzId, AnnehmenAnfrage Daten);

public sealed class AnnehmenHandler(EinsatzDienst dienst, IEnumerable<ITeilnahmeBeendet> beendet, Statusdienst? status = null) : IHandler<AnnehmenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(AnnehmenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (!k.Einsatz.Laeuft)
        {
            return Einsatz.BeendetFehler();
        }

        if (k.Konfig.Einrueckoptionen.FirstOrDefault(o => o.Id == anfrage.Daten.EinrueckoptionId) is not { Aktiv: true } option || option.Kategorie != k.Einsatz.Kategorie)
        {
            return Fehler.Validierung("einsatz.option_ungueltig", "Diese Einrückoption gibt es hier nicht.");
        }

        var andere = (await dienst.Speicher.AktiveTeilnahmenAsync(anfrage.Akteur, ct)).Where(t => t.EinsatzId != k.Einsatz.Id).ToList();
        if (andere.Count > 0 && !anfrage.Daten.Wechseln)
        {
            return Fehler.Konflikt("einsatz.andere_teilnahme", "Du nimmst an einem anderen Einsatz teil. Wechseln?");
        }

        foreach (var t in andere)
        {
            t.Austreten(dienst.Jetzt, entfernt: false);
            dienst.Loggen(t.EinsatzId, anfrage.Akteur, "wechsel", new Dictionary<string, string> { ["ziel"] = k.Einsatz.Id.ToString(), ["meldung"] = k.Einsatz.Meldung });
        }

        var wieder = k.Ich is { Aktiv: false };
        var wechsel = k.Ich is { Aktiv: true } && k.Ich.EinrueckoptionId != option.Id;
        var teilnahme = k.Ich;
        if (teilnahme is not null)
        {
            teilnahme.Wiedereintreten(option.Id, dienst.Jetzt);
        }
        else
        {
            teilnahme = Teilnahme.Annehmen(k.Einsatz.Id, anfrage.Akteur, option.Id, dienst.Jetzt);
            dienst.Speicher.Hinzufuegen(teilnahme);
        }

        // ST-03: Ziel und Anfangsstatus aus der Einrückoption
        if (status is not null && k.FunktionAn(Statusdienst.Funktion) && (k.Ich is null || wieder || wechsel))
        {
            await status.AnfangAsync(k.Einsatz, teilnahme, option, ct);
        }

        if (k.Ich is null || wieder || wechsel)
        {
            dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, wechsel ? "option" : wieder ? "wiedereintritt" : "annahme", new Dictionary<string, string> { ["option"] = option.Name });
        }

        await dienst.Speicher.SpeichernAsync(ct);
        foreach (var t in andere)
        {
            await TeilnahmeEnde.MeldenAsync(beendet, t.EinsatzId, anfrage.Akteur, ct);
            await dienst.Meldungen.GeaendertAsync(t.EinsatzId, ct);
        }

        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Austreten (EI-07).</summary>
public sealed record AustretenBefehl(Guid Akteur, Guid EinsatzId);

public sealed class AustretenHandler(EinsatzDienst dienst, IEnumerable<ITeilnahmeBeendet> beendet) : IHandler<AustretenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(AustretenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (!k.Teilnehmend)
        {
            return EinsatzDienst.KeineTeilnahme;
        }

        k.Ich!.Austreten(dienst.Jetzt, entfernt: false);
        dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "austritt");
        await dienst.Speicher.SpeichernAsync(ct);
        await TeilnahmeEnde.MeldenAsync(beendet, k.Einsatz.Id, anfrage.Akteur, ct);
        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Spezialrolle einer Einsatzkraft setzen (EI-09, EI-11), durch die Einsatzleitung.</summary>
public sealed record SpezialrolleSetzenBefehl(Guid Akteur, Guid EinsatzId, Guid KontoId, Guid? SpezialrolleId);

public sealed class SpezialrolleSetzenHandler(EinsatzDienst dienst) : IHandler<SpezialrolleSetzenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(SpezialrolleSetzenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (!k.Leitung)
        {
            return EinsatzDienst.KeineLeitung;
        }

        if (k.Aktive.FirstOrDefault(t => t.KontoId == anfrage.KontoId) is not { } teilnahme)
        {
            return Fehler.NichtGefunden("einsatz.einsatzkraft_nicht_gefunden", "Diese Person nimmt nicht teil.");
        }

        SpezialrolleDto? rolle = null;
        if (anfrage.SpezialrolleId is { } id
            && ((rolle = k.Konfig.Spezialrollen.FirstOrDefault(r => r.Id == id)) is not { Aktiv: true } || rolle.Kategorie != k.Einsatz.Kategorie))
        {
            return Fehler.Validierung("einsatz.rolle_ungueltig", "Diese Spezialrolle gibt es hier nicht.");
        }

        if (teilnahme.SpezialrolleId == anfrage.SpezialrolleId)
        {
            return Erledigt.Wert;
        }

        teilnahme.RolleSetzen(anfrage.SpezialrolleId);
        dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "rolle", new Dictionary<string, string>
        {
            ["person"] = await dienst.NameAsync(anfrage.KontoId, ct),
            ["rolle"] = rolle?.Name ?? string.Empty,
        });
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Einsatzkraft entfernen (EI-11), durch die Einsatzleitung.</summary>
public sealed record EinsatzkraftEntfernenBefehl(Guid Akteur, Guid EinsatzId, Guid KontoId);

public sealed class EinsatzkraftEntfernenHandler(EinsatzDienst dienst, IEnumerable<ITeilnahmeBeendet> beendet) : IHandler<EinsatzkraftEntfernenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(EinsatzkraftEntfernenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (!k.Leitung)
        {
            return EinsatzDienst.KeineLeitung;
        }

        if (k.Aktive.FirstOrDefault(t => t.KontoId == anfrage.KontoId) is not { } teilnahme)
        {
            return Fehler.NichtGefunden("einsatz.einsatzkraft_nicht_gefunden", "Diese Person nimmt nicht teil.");
        }

        teilnahme.Austreten(dienst.Jetzt, entfernt: true);
        dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "entfernt", new Dictionary<string, string> { ["person"] = await dienst.NameAsync(anfrage.KontoId, ct) });
        await dienst.Speicher.SpeichernAsync(ct);
        await TeilnahmeEnde.MeldenAsync(beendet, k.Einsatz.Id, anfrage.KontoId, ct);
        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Nachbieten (EI-18); alarmiert nur die neu Aufgebotenen.</summary>
public sealed record NachbietenBefehl(Guid Akteur, Guid EinsatzId, NachbietenAnfrage Daten);

public sealed class NachbietenHandler(EinsatzDienst dienst, Verbunddienst? verbund = null) : IHandler<NachbietenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(NachbietenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (!k.Leitung)
        {
            return EinsatzDienst.KeineLeitung;
        }

        var d = anfrage.Daten;
        var pruefung = await EinsatzStartenHandler.AufgebotPruefenAsync(dienst, anfrage.Akteur, k.Typ, d.Gruppen ?? [], d.Personen ?? [], d.Alle, ct);
        if (!pruefung.IstErfolg)
        {
            return pruefung.Fehler;
        }

        var partner = d.Partner is { Count: > 0 } ? d.Partner : null;
        if (partner is not null)
        {
            var p = verbund is null ? EinsatzStartenHandler.KeinePartner : await verbund.PruefenAsync(anfrage.Akteur, partner, ct);
            if (!p.IstErfolg)
            {
                return p.Fehler;
            }
        }

        var neu = k.Einsatz.Nachbieten(d.Gruppen ?? [], d.Personen ?? [], d.Alle);
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        if (partner is not null)
        {
            var r = await verbund!.AufbietenAsync(k.Einsatz, anfrage.Akteur, partner, ct);
            if (!r.IstErfolg)
            {
                return r.Fehler;
            }
        }

        if (neu.Wert.Leer)
        {
            await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
            return Erledigt.Wert;
        }

        var gruppen = await dienst.GruppenAsync(ct);
        var personen = await dienst.MitgliederAsync(ct);
        dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "nachgeboten", new Dictionary<string, string>
        {
            ["gruppen"] = string.Join(", ", gruppen.Where(g => neu.Wert.Gruppen.Contains(g.Id)).Select(g => g.Name)),
            ["personen"] = string.Join(", ", personen.Where(p => neu.Wert.Personen.Contains(p.KontoId)).Select(p => p.Name)),
            ["alle"] = neu.Wert.Alle ? "1" : "0",
        });
        await dienst.Speicher.SpeichernAsync(ct);
        if (k.Typ is { } typ)
        {
            // Wer schon vorher aufgeboten war, erhält keinen zweiten Alarm.
            var vorher = (await dienst.AufgeboteneAsync(k.Einsatz, typ, new Aufgebot([.. k.Einsatz.Gruppen.Except(neu.Wert.Gruppen)], [.. k.Einsatz.Personen.Except(neu.Wert.Personen)], k.Einsatz.AlleAufgeboten && !neu.Wert.Alle), ct)).ToHashSet();
            vorher.UnionWith(k.Teilnahmen.Select(t => t.KontoId));
            var neue = (await dienst.AufgeboteneAsync(k.Einsatz, typ, neu.Wert, ct)).Where(x => !vorher.Contains(x)).ToList();
            await EinsatzStartenHandler.AlarmierenAsync(dienst, k.Einsatz, typ, new Aufgebot([], neue, false), anfrage.Akteur, ct);
        }

        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Beitritt für alle erlauben (EI-17), ohne Alarm.</summary>
public sealed record BeitrittBefehl(Guid Akteur, Guid EinsatzId, bool Erlaubt);

public sealed class BeitrittHandler(EinsatzDienst dienst) : IHandler<BeitrittBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(BeitrittBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (!k.Leitung)
        {
            return EinsatzDienst.KeineLeitung;
        }

        if (k.Einsatz.BeitrittFuerAlle == anfrage.Erlaubt)
        {
            return Erledigt.Wert;
        }

        var ergebnis = k.Einsatz.BeitrittErlauben(anfrage.Erlaubt);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, anfrage.Erlaubt ? "beitritt_alle" : "beitritt_aufgebot");
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Einsatz beenden (EI-11); alle treten aus, die Teilnehmenden erhalten eine Meldung (EI-26).</summary>
public sealed record BeendenBefehl(Guid Akteur, Guid EinsatzId);

public sealed class BeendenHandler(EinsatzDienst dienst, IEnumerable<ITeilnahmeBeendet> beendet, Verbunddienst? verbund = null) : IHandler<BeendenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(BeendenBefehl anfrage, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler;
        }

        var k = geladen.Wert;
        if (!k.Leitung)
        {
            return EinsatzDienst.KeineLeitung;
        }

        var teilnehmende = k.Aktive.Select(t => t.KontoId).Where(x => x != anfrage.Akteur).ToList();
        var ergebnis = k.Einsatz.Beenden(anfrage.Akteur, dienst.Jetzt);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        foreach (var t in k.Aktive)
        {
            t.Austreten(dienst.Jetzt, entfernt: false);
        }

        await Aufzeichnen.SchliessenAsync(dienst, k.Einsatz.Id, ct);
        dienst.Loggen(k.Einsatz.Id, anfrage.Akteur, "ende");
        await dienst.Speicher.SpeichernAsync(ct);
        await TeilnahmeEnde.MeldenAsync(beendet, k.Einsatz.Id, null, ct);
        var stufe = k.Typ?.WirksameStufeEnde ?? "Normal";
        await dienst.MeldenAsync(teilnehmende, new MeldungDto("ende", string.Empty, k.Einsatz.Id, stufe, k.Einsatz.Typname, k.Einsatz.Meldung, k.Einsatz.Typfarbe, null), ct);

        // PW-06: Übrige Alarmierte (bei Stufe «Keine» auch die Teilnehmenden) erhalten nur die Rücknahme des Alarms
        var ruecknahme = (await dienst.AufgeboteneAsync(k.Einsatz, k.Typ, null, ct))
            .Where(x => x != anfrage.Akteur && (stufe == "Keine" || !teilnehmende.Contains(x))).ToList();
        if (ruecknahme.Count > 0 && k.Einsatz.Kategorie != "Sekundaer")
        {
            await dienst.Meldungen.SendenAsync(ruecknahme, new MeldungDto("ruecknahme", string.Empty, k.Einsatz.Id, "Leise", k.Einsatz.Typname, k.Einsatz.Meldung, k.Einsatz.Typfarbe, null), push: true, ct);
        }

        // LO-18: Einsatzfeedback automatisch anfordern, wenn für den Typ eingestellt
        await Feedbackhilfe.AutomatischAsync(dienst, k.Einsatz, ct);
        if (verbund is not null)
        {
            // PO-09: Das Ende der auslösenden Organisation beendet die verknüpften Einsätze
            await verbund.BeendetAsync(k.Einsatz.Id, ct);
        }

        await dienst.Meldungen.GeaendertAsync(k.Einsatz.Id, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Eigenen Standort setzen (EK-01); geteilt nur, wenn die Einrückoption es vorsieht oder von Hand gesetzt.</summary>
public sealed record StandortBefehl(Guid Akteur, StandortAnfrage Daten);

public sealed class StandortHandler(EinsatzDienst dienst, IEnumerable<IStandortEmpfaenger> empfaenger, Statusdienst? status = null, IOrtsnamen? orte = null) : IHandler<StandortBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(StandortBefehl anfrage, CancellationToken ct)
    {
        // EI-36: Der Standort geht immer an den Einsatz, an dem man teilnimmt.
        if (await dienst.Speicher.AktiveTeilnahmenAsync(anfrage.Akteur, ct) is not [var teilnahme, ..])
        {
            return EinsatzDienst.KeineTeilnahme;
        }

        var konfig = await dienst.KonfigurationAsync(ct);
        var d = anfrage.Daten;
        var teilen = konfig.Einrueckoptionen.FirstOrDefault(o => o.Id == teilnahme.EinrueckoptionId)?.StandortTeilen == true;
        if (!teilen && !d.Manuell && d.Breite is not null)
        {
            return Fehler.Validierung("einsatz.standort_nicht_geteilt", "Mit dieser Einrückoption wird der Standort nicht geteilt.");
        }

        var (alteBreite, alteLaenge, alteZeit) = (teilnahme.Breite, teilnahme.Laenge, teilnahme.StandortZeit);
        var ergebnis = teilnahme.StandortSetzen(d.Breite, d.Laenge, d.Genauigkeit, d.Manuell, dienst.Jetzt);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        // ST-04: Automatik serverseitig, damit Web, native App und Hintergrundstandort gleich wirken
        var statusGeaendert = false;
        if (status is not null && await dienst.Speicher.EinsatzAsync(teilnahme.EinsatzId, ct) is { Laeuft: true } laufend)
        {
            var typ = await dienst.Einsatzkonfiguration.EinsatztypAsync(laufend.EinsatztypId, ct);
            if (typ?.FunktionenAus.Contains(Statusdienst.Funktion) != true && konfig.Funktionen.Contains(Statusdienst.Funktion))
            {
                await status.SicherstellenAsync(laufend, teilnahme, ct);
                statusGeaendert = await status.AutomatikAsync(laufend, teilnahme, alteBreite, alteLaenge, alteZeit, ct);
            }
        }

        if (d is { Breite: { } fb, Laenge: { } fl }
            && teilnahme.FahrtVerfolgen(alteBreite, alteLaenge, alteZeit, fb, fl, dienst.Jetzt, !d.Manuell && d.AbstandGewaesser is not < Fahrten.UferMeter) is { } fahrt)
        {
            // EK-05: Fahrt ins Einsatzlog, mit Ortschaften statt Koordinaten
            var (art, daten) = await Fahrten.ArtAsync(fahrt, orte, ct);
            dienst.Loggen(teilnahme.EinsatzId, anfrage.Akteur, art, daten);
        }

        if (d is { Breite: { } b, Laenge: { } l })
        {
            // AR-03: jede Standortmeldung, solange die Aufzeichnung läuft
            Aufzeichnen.Punkt(dienst, await dienst.Speicher.EinsatzAsync(teilnahme.EinsatzId, ct), Spurart.Person, anfrage.Akteur.ToString(), null, b, l, dienst.Jetzt);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        if (statusGeaendert)
        {
            await dienst.Meldungen.GeaendertAsync(teilnahme.EinsatzId, ct);
        }

        if (d is { Breite: { } breite, Laenge: { } laenge } && empfaenger.Any())
        {
            // Weitergabe z. B. an die abgesuchten Strecken (SG-20); Funktionen des Typs wie im Einsatz
            var einsatz = await dienst.Speicher.EinsatzAsync(teilnahme.EinsatzId, ct);
            var typ = einsatz is null ? null : await dienst.Einsatzkonfiguration.EinsatztypAsync(einsatz.EinsatztypId, ct);
            var funktionen = konfig.Funktionen.Where(f => typ?.FunktionenAus.Contains(f) != true).ToList();
            var bewegung = d.Bewegung is "fahrzeug" or "schnell" or "bewegt" or "still" ? d.Bewegung : null;
            var abstand = d.AbstandGewaesser is >= 0 and < 100_000 ? d.AbstandGewaesser : null;
            var meldung = new StandortMeldung(teilnahme.EinsatzId, anfrage.Akteur, funktionen, breite, laenge, d.Genauigkeit, d.Manuell, dienst.Jetzt, abstand, bewegung);
            foreach (var e in empfaenger)
            {
                await e.StandortAsync(meldung, ct);
            }
        }

        return Erledigt.Wert;
    }
}

/// <summary>Ortschaft zu einem Punkt (EK-05); null, wenn keine bekannt ist oder der Dienst nicht antwortet.</summary>
public interface IOrtsnamen
{
    Task<string?> OrtschaftAsync(double breite, double laenge, CancellationToken ct);
}

/// <summary>Logeintrag einer erkannten Fahrt (EK-05): «fährt von A nach B (ca. X km Luftlinie, Ø Y km/h)».</summary>
internal static class Fahrten
{
    /// <summary>Näher an der Gewässerachse gilt eine schnelle Bewegung als Boot, nicht als Fahrt.</summary>
    public const double UferMeter = 30;

    public static async Task<(string Art, Dictionary<string, string> Daten)> ArtAsync(Fahrtabschnitt f, IOrtsnamen? orte, CancellationToken ct)
    {
        var daten = new Dictionary<string, string>
        {
            ["km"] = (f.Meter / 1000).ToString("0.0", CultureInfo.InvariantCulture),
            ["kmh"] = Math.Round(f.Meter / f.Sekunden * 3.6).ToString(CultureInfo.InvariantCulture),
        };
        var von = orte is null ? null : await orte.OrtschaftAsync(f.VonBreite, f.VonLaenge, ct);
        var nach = orte is null ? null : await orte.OrtschaftAsync(f.NachBreite, f.NachLaenge, ct);
        if (von is null || nach is null)
        {
            return (f.Beendet ? "fahrt_ohne_ort" : "fahrt_ohne_ort_unterwegs", daten);
        }

        daten["von"] = von;
        daten["nach"] = nach;
        return (von == nach ? f.Beendet ? "fahrt_innerhalb" : "fahrt_innerhalb_unterwegs" : f.Beendet ? "fahrt" : "fahrt_unterwegs", daten);
    }
}

public sealed record SuchgebietErreichtBefehl(Guid Akteur);

/// <summary>«Suchgebiet erreicht» (EK-06): das Gerät erkennt es am Suchgebiet, der Server loggt es einmal je Teilnahme.</summary>
public sealed class SuchgebietErreichtHandler(EinsatzDienst dienst) : IHandler<SuchgebietErreichtBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(SuchgebietErreichtBefehl anfrage, CancellationToken ct)
    {
        if (await dienst.Speicher.AktiveTeilnahmenAsync(anfrage.Akteur, ct) is not [var teilnahme, ..])
        {
            return EinsatzDienst.KeineTeilnahme;
        }

        if (await dienst.Speicher.EinsatzAsync(teilnahme.EinsatzId, ct) is not { Laeuft: true } || !teilnahme.SuchgebietErreichen(dienst.Jetzt))
        {
            return Erledigt.Wert;
        }

        dienst.Loggen(teilnahme.EinsatzId, anfrage.Akteur, "suchgebiet");
        await dienst.Speicher.SpeichernAsync(ct);
        await dienst.Meldungen.GeaendertAsync(teilnahme.EinsatzId, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Gibt das Ende einer Teilnahme an andere Module weiter (z. B. Notruf und Wasserzeit beenden).</summary>
internal static class TeilnahmeEnde
{
    public static async Task MeldenAsync(IEnumerable<ITeilnahmeBeendet> empfaenger, Guid einsatzId, Guid? kontoId, CancellationToken ct)
    {
        foreach (var e in empfaenger)
        {
            await e.BeendetAsync(einsatzId, kontoId, ct);
        }
    }
}
