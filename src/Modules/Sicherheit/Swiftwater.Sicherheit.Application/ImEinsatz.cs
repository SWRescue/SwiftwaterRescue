using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Sicherheit.Contracts;
using Swiftwater.Sicherheit.Domain;
using Swiftwater.Umwelt.Contracts;

namespace Swiftwater.Sicherheit.Application;

public sealed record SicherheitsstandAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record NotrufAusloesenBefehl(Guid Akteur, Guid EinsatzId, NotrufAnfrage Daten);

public sealed record NotrufQuittierenBefehl(Guid Akteur, Guid EinsatzId, Guid NotrufId);

public sealed record NotrufBeendenBefehl(Guid Akteur, Guid EinsatzId, Guid NotrufId);

public sealed record WasserzeitStartenBefehl(Guid Akteur, Guid EinsatzId, WasserzeitAnfrage Daten);

public sealed record WasserzeitBeendenBefehl(Guid Akteur, Guid EinsatzId, WasserzeitAnfrage Daten);

public sealed record KaelteschutzSetzenBefehl(Guid Akteur, Guid EinsatzId, KaelteschutzAnfrage Daten);

public sealed record WassertemperaturSetzenBefehl(Guid Akteur, Guid EinsatzId, WassertemperaturAnfrage Daten);

public sealed record TotmannAntwortBefehl(Guid Akteur, Guid EinsatzId, Guid MeldungId, TotmannAntwortAnfrage Daten);

/// <summary>
/// Sicherheit im Einsatz: Notruf (SO-01 bis SO-06), Wasserzeit (WZT-01 bis WZT-11) und Totmann (TM-01 bis TM-08).
/// Rechte und Teilnahme nach den Regeln des Einsatz-Kerns; Warnungen und Totmann prüft die Abfrage des Stands
/// (höchstens alle 5 Sekunden je Einsatz) und jede Standortmeldung.
/// </summary>
public sealed class SicherheitImEinsatz(
    ISicherheitsSpeicher speicher,
    IEinsatzZugriff einsaetze,
    IEinsatzorte orte,
    IWassertemperatur temperatur,
    TimeProvider zeit,
    ITeilnahmestatus? teilnahmestatus = null) :
    IHandler<SicherheitsstandAbfrage, SicherheitsstandDto>,
    IHandler<NotrufAusloesenBefehl, Erledigt>,
    IHandler<NotrufQuittierenBefehl, Erledigt>,
    IHandler<NotrufBeendenBefehl, Erledigt>,
    IHandler<WasserzeitStartenBefehl, Erledigt>,
    IHandler<WasserzeitBeendenBefehl, Erledigt>,
    IHandler<KaelteschutzSetzenBefehl, Erledigt>,
    IHandler<WassertemperaturSetzenBefehl, Erledigt>,
    IHandler<TotmannAntwortBefehl, Erledigt>,
    IStandortEmpfaenger,
    IStatusEmpfaenger
{
    public const string FunktionNotruf = "sos";
    public const string FunktionWasserzeit = "wtime";
    public const string FunktionTotmann = "dman";

    internal static readonly Fehler FunktionAus = Fehler.Verboten("funktion.aus", "Diese Funktion ist beim Einsatztyp ausgeschaltet.");
    internal static readonly Fehler KeineLeitung = Fehler.Verboten("einsatz.keine_leitung", "Nur die Einsatzleitung darf das.");
    internal static readonly Fehler KeineTeilnahme = Fehler.Verboten("einsatz.keine_teilnahme", "Nur wer teilnimmt, darf das.");
    private static readonly Fehler NotrufFehlt = Fehler.NichtGefunden("sicherheit.notruf_nicht_gefunden", "Diesen Notruf gibt es nicht.");
    private static readonly Fehler PersonFehlt = Fehler.NichtGefunden("einsatz.einsatzkraft_nicht_gefunden", "Diese Person nimmt nicht teil.");

    private DateTimeOffset Jetzt => zeit.GetUtcNow();

    // ---------- Stand ----------
    public async Task<Result<SicherheitsstandDto>> Handle(SicherheitsstandAbfrage anfrage, CancellationToken ct)
    {
        var k = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, null, teilnehmen: false, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var (z, kraefte) = k.Wert;
        var e = await speicher.EinstellungenAsync(ct);
        var s = await speicher.EinsatzAsync(z.Id, ct);
        if (z.Laeuft && s.PruefungFaellig(Jetzt))
        {
            var geaendert = await PruefenAsync(z, kraefte, e, s, ct);
            await speicher.SpeichernAsync(ct);
            if (geaendert)
            {
                await einsaetze.GeaendertAsync(z.Id, ct);
            }
        }

        return await StandAsync(anfrage.Akteur, z, kraefte, e, s, ct);
    }

    private async Task<SicherheitsstandDto> StandAsync(Guid akteur, EinsatzZugriffDto z, IReadOnlyList<EinsatzkraftStandDto> kraefte, Sicherheitseinstellungen e, Einsatzsicherheit s, CancellationToken ct)
    {
        var jetzt = Jetzt;
        var notrufAn = z.FunktionAn(FunktionNotruf);
        var wasserAn = z.FunktionAn(FunktionWasserzeit);
        var totmannAn = z.FunktionAn(FunktionTotmann);
        var nb = e.Notruf;
        var w = e.Wasserzeit;

        IReadOnlyList<NotrufDto> notrufe = notrufAn
            ? [.. (await speicher.NotrufeAsync(z.Id, true, ct)).Select(n => new NotrufDto(
                n.Id, n.KontoId, Name(kraefte, n.KontoId), n.Breite, n.Laenge, n.Ausgeloest, n.Automatisch,
                n.QuittiertVon is { } q ? Name(kraefte, q) : null, n.Quittiert, n.KontoId == akteur, n.KontoId == akteur || z.Leitung))]
            : [];

        var laufend = wasserAn ? await speicher.WasserzeitenAsync(z.Id, true, ct) : [];
        var zustaende = wasserAn || totmannAn ? await speicher.ZustaendeAsync(z.Id, ct) : [];
        var person = wasserAn ? await speicher.KaelteschutzAsync(akteur, ct) : null;
        var mein = Wasserzeitregel.Kaelteschutz(w, zustaende.FirstOrDefault(x => x.KontoId == akteur)?.Kaelteschutz, person);
        WassertemperaturDto? grad = !wasserAn ? null
            : s.GradManuell is { } m ? new WassertemperaturDto(m, "manuell", null, s.GradManuellZeit)
            : s.GradGemessen is { } g ? new WassertemperaturDto(g, "station", s.Station, s.Messzeit)
            : null;

        IReadOnlyList<TotmannDto> totmann = [];
        var ichUeberwacht = false;
        if (totmannAn)
        {
            ichUeberwacht = zustaende.Any(x => x.KontoId == akteur && x.UeberwachtSeit is not null);
            totmann = [.. (await speicher.TotmannAsync(z.Id, true, ct))
                .Where(t => z.Leitung || (t.KontoId == akteur && t.Art == Totmannart.Stillstand))
                .Select(t => new TotmannDto(t.Id, t.KontoId, Name(kraefte, t.KontoId), t.Art == Totmannart.Stillstand ? "stillstand" : "verloren",
                    t.Beginn, t.Eskaliert is not null, t.Breite, t.Laenge, t.StandortZeit, t.KontoId == akteur))];
        }

        // Hinweise: Wasserzeit mit Vorwarnung oder erreichtem Richtwert, für die Person selbst und die Einsatzleitung
        IReadOnlyList<HinweisDto> hinweise = [.. laufend
            .Where(x => x.GemeldeteStufe > 0 && x.Gemeldet is not null && (z.Leitung || x.KontoId == akteur))
            .Select(x => new HinweisDto(x.GemeldeteStufe == 2 ? "wasserzeit_richtwert" : "wasserzeit_vorwarnung", $"w:{x.Id}:{x.GemeldeteStufe}",
                Name(kraefte, x.KontoId), w.Stufe, x.Gemeldet!.Value))];

        return new SicherheitsstandDto(
            notrufAn,
            new NotrufbedienungDto(nb.HaltenS, nb.CountdownS, nb.Bestaetigen),
            notrufe,
            wasserAn,
            w.Angeboten,
            mein,
            grad,
            [.. laufend.Select(x => new WasserzeitDto(x.Id, x.KontoId, Name(kraefte, x.KontoId), x.Start, x.Kaelteschutz, x.RichtwertS,
                w.Warnstufe(jetzt - x.Start, x.RichtwertS), x.Automatisch))],
            [.. zustaende.Where(x => x.Kaelteschutz is not null && kraefte.Any(kr => kr.KontoId == x.KontoId)).Select(x => new KaelteschutzDto(x.KontoId, x.Kaelteschutz!))],
            totmannAn,
            ichUeberwacht,
            totmann,
            hinweise);
    }

    // ---------- Notruf ----------
    public async Task<Result<Erledigt>> Handle(NotrufAusloesenBefehl anfrage, CancellationToken ct)
    {
        var k = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, FunktionNotruf, teilnehmen: true, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var (z, kraefte) = k.Wert;
        if ((await speicher.NotrufeAsync(z.Id, true, ct)).Any(n => n.KontoId == anfrage.Akteur))
        {
            return Erledigt.Wert;
        }

        var ich = kraefte.First(x => x.KontoId == anfrage.Akteur);
        var d = anfrage.Daten;
        var (breite, laenge) = d.Breite is not null && d.Laenge is not null ? (d.Breite, d.Laenge) : (ich.Breite, ich.Laenge);
        var neu = Notruf.Ausloesen(z.Id, anfrage.Akteur, breite, laenge, Jetzt);
        if (!neu.IstErfolg)
        {
            return neu.Fehler;
        }

        speicher.Hinzufuegen(neu.Wert);
        foreach (var t in (await speicher.TotmannAsync(z.Id, true, ct)).Where(t => t.KontoId == anfrage.Akteur))
        {
            t.NotrufSetzen(neu.Wert.Id);
            t.Beenden(null, Totmannende.Notruf, Jetzt);
        }

        await speicher.SpeichernAsync(ct);
        await NotrufMeldenAsync(z, kraefte, neu.Wert, await speicher.EinstellungenAsync(ct), ct);
        await einsaetze.GeaendertAsync(z.Id, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(NotrufQuittierenBefehl anfrage, CancellationToken ct)
    {
        var k = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, FunktionNotruf, teilnehmen: true, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var (z, kraefte) = k.Wert;
        if ((await speicher.NotrufeAsync(z.Id, false, ct)).FirstOrDefault(n => n.Id == anfrage.NotrufId) is not { } notruf)
        {
            return NotrufFehlt;
        }

        var erste = notruf.Quittieren(anfrage.Akteur, Jetzt);
        if (!erste.IstErfolg)
        {
            return erste.Fehler;
        }

        if (erste.Wert)
        {
            await speicher.SpeichernAsync(ct);
            var name = Name(kraefte, anfrage.Akteur);
            await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, "sos_quittiert", new Dictionary<string, string> { ["person"] = Name(kraefte, notruf.KontoId) }, ct);
            await einsaetze.MeldenAsync([notruf.KontoId], z.Id, "sos", "Hoch", "SOS quittiert", $"{name} hat deinen Notruf quittiert.", ct);
            await einsaetze.GeaendertAsync(z.Id, ct);
        }

        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(NotrufBeendenBefehl anfrage, CancellationToken ct)
    {
        var k = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, FunktionNotruf, teilnehmen: true, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var (z, kraefte) = k.Wert;
        if ((await speicher.NotrufeAsync(z.Id, false, ct)).FirstOrDefault(n => n.Id == anfrage.NotrufId) is not { } notruf)
        {
            return NotrufFehlt;
        }

        if (notruf.KontoId != anfrage.Akteur && !z.Leitung)
        {
            return KeineLeitung;
        }

        if (!notruf.Beenden(anfrage.Akteur, Jetzt))
        {
            return Erledigt.Wert;
        }

        await speicher.SpeichernAsync(ct);
        var person = Name(kraefte, notruf.KontoId);
        await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, "sos_ende", new Dictionary<string, string> { ["person"] = person }, ct);
        var e = await speicher.EinstellungenAsync(ct);
        var empfaenger = Notrufregel.Empfaenger(e.Notruf, notruf, Kraefte(kraefte)).Append(notruf.KontoId).Where(x => x != anfrage.Akteur).Distinct().ToList();
        await einsaetze.MeldenAsync(empfaenger, z.Id, "sos", "Normal", "Notruf beendet", $"Der Notruf von {person} ist beendet.", ct);
        await einsaetze.GeaendertAsync(z.Id, ct);
        return Erledigt.Wert;
    }

    private async Task NotrufMeldenAsync(EinsatzZugriffDto z, IReadOnlyList<EinsatzkraftStandDto> kraefte, Notruf notruf, Sicherheitseinstellungen e, CancellationToken ct)
    {
        var name = Name(kraefte, notruf.KontoId);
        await einsaetze.LoggenAsync(z.Id, notruf.KontoId, notruf.Automatisch ? "sos_auto" : "sos", null, ct);
        var empfaenger = Notrufregel.Empfaenger(e.Notruf, notruf, Kraefte(kraefte));
        await einsaetze.MeldenAsync(empfaenger, z.Id, "sos", "Kritisch", "SOS", notruf.Automatisch
            ? $"{name} bewegt sich nicht und antwortet nicht: Notruf automatisch ausgelöst."
            : $"{name} hat einen Notruf ausgelöst.", ct);
    }

    // ---------- Wasserzeit ----------

    /// <summary>ST-07: Status «Im Wasser» gesetzt oder verlassen; ohne Funktion Wasserzeit bleibt es ein normaler Status.</summary>
    public async Task WasserAsync(Guid einsatzId, Guid kontoId, bool imWasser, Guid akteur, CancellationToken ct)
    {
        var daten = new WasserzeitAnfrage(kontoId == akteur ? null : kontoId, null);
        _ = imWasser
            ? await Handle(new WasserzeitStartenBefehl(akteur, einsatzId, daten), ct)
            : await Handle(new WasserzeitBeendenBefehl(akteur, einsatzId, daten), ct);
    }

    private async Task WasserstatusAsync(Guid einsatzId, Guid kontoId, bool imWasser, Guid? akteur, CancellationToken ct)
    {
        if (teilnahmestatus is not null)
        {
            await teilnahmestatus.WasserAsync(einsatzId, kontoId, imWasser, akteur, ct);
        }
    }
    public async Task<Result<Erledigt>> Handle(WasserzeitStartenBefehl anfrage, CancellationToken ct)
    {
        var k = await WasserzeitKontextAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Daten.KontoId, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var (z, kraefte, ziel) = k.Wert;
        if ((await speicher.WasserzeitenAsync(z.Id, true, ct)).Any(w => w.KontoId == ziel))
        {
            return Erledigt.Wert;
        }

        var e = await speicher.EinstellungenAsync(ct);
        var zustand = await speicher.ZustandAsync(z.Id, ziel, ct);
        var person = await PersonAsync(ziel, ct);
        string schutz;
        if (anfrage.Daten.Kaelteschutz is { } gewaehlt)
        {
            if (!e.Wasserzeit.Angeboten.Contains(gewaehlt))
            {
                return Wasserzeitregel.Ungueltig;
            }

            schutz = gewaehlt;
            zustand.KaelteschutzSetzen(gewaehlt);
        }
        else
        {
            schutz = Wasserzeitregel.Kaelteschutz(e.Wasserzeit, zustand.Kaelteschutz, person);
        }

        person.Verwendet(schutz);
        var s = await speicher.EinsatzAsync(z.Id, ct);
        var w = Wasserzeit.Starten(z.Id, ziel, schutz, false, anfrage.Akteur, Jetzt, e.Wasserzeit, s.Grad);
        speicher.Hinzufuegen(w);
        zustand.WasserZuruecksetzen();
        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, "wz_start", new Dictionary<string, string>
        {
            ["person"] = Name(kraefte, ziel),
            ["kaelteschutz"] = schutz,
            ["minuten"] = (w.RichtwertS / 60).ToString(System.Globalization.CultureInfo.InvariantCulture),
        }, ct);
        await WasserstatusAsync(z.Id, ziel, true, anfrage.Akteur, ct);
        await einsaetze.GeaendertAsync(z.Id, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(WasserzeitBeendenBefehl anfrage, CancellationToken ct)
    {
        var k = await WasserzeitKontextAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Daten.KontoId, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var (z, kraefte, ziel) = k.Wert;
        if ((await speicher.WasserzeitenAsync(z.Id, true, ct)).FirstOrDefault(w => w.KontoId == ziel) is not { } laufend)
        {
            return Erledigt.Wert;
        }

        laufend.Beenden(anfrage.Akteur, Jetzt);
        (await speicher.ZustandAsync(z.Id, ziel, ct)).WasserZuruecksetzen();
        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, "wz_ende", new Dictionary<string, string>
        {
            ["person"] = Name(kraefte, ziel),
            ["minuten"] = Minuten(laufend.Dauer(Jetzt)),
        }, ct);
        await WasserstatusAsync(z.Id, ziel, false, anfrage.Akteur, ct);
        await einsaetze.GeaendertAsync(z.Id, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(KaelteschutzSetzenBefehl anfrage, CancellationToken ct)
    {
        var k = await WasserzeitKontextAsync(anfrage.Akteur, anfrage.EinsatzId, anfrage.Daten.KontoId, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var (z, kraefte, ziel) = k.Wert;
        var e = await speicher.EinstellungenAsync(ct);
        var schutz = anfrage.Daten.Kaelteschutz;
        if (!e.Wasserzeit.Angeboten.Contains(schutz))
        {
            return Wasserzeitregel.Ungueltig;
        }

        (await speicher.ZustandAsync(z.Id, ziel, ct)).KaelteschutzSetzen(schutz);
        if ((await speicher.WasserzeitenAsync(z.Id, true, ct)).FirstOrDefault(w => w.KontoId == ziel) is { } laufend)
        {
            laufend.KaelteschutzSetzen(schutz, e.Wasserzeit, Jetzt);
        }

        if (ziel == anfrage.Akteur)
        {
            (await PersonAsync(ziel, ct)).Verwendet(schutz);
        }

        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, "wz_kaelteschutz", new Dictionary<string, string> { ["person"] = Name(kraefte, ziel), ["kaelteschutz"] = schutz }, ct);
        await einsaetze.GeaendertAsync(z.Id, ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(WassertemperaturSetzenBefehl anfrage, CancellationToken ct)
    {
        var k = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, FunktionWasserzeit, teilnehmen: true, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var z = k.Wert.Einsatz;
        if (!z.Leitung)
        {
            return KeineLeitung;
        }

        var s = await speicher.EinsatzAsync(z.Id, ct);
        var r = s.GradSetzen(anfrage.Daten.Grad, Jetzt);
        if (!r.IstErfolg)
        {
            return r.Fehler;
        }

        var e = await speicher.EinstellungenAsync(ct);
        foreach (var w in await speicher.WasserzeitenAsync(z.Id, true, ct))
        {
            w.Berechnen(e.Wasserzeit, s.Grad, Jetzt);
        }

        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, anfrage.Daten.Grad is null ? "wz_temperatur_station" : "wz_temperatur", new Dictionary<string, string>
        {
            ["grad"] = s.GradManuell?.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
        }, ct);
        await einsaetze.GeaendertAsync(z.Id, ct);
        return Erledigt.Wert;
    }

    // ---------- Totmann ----------
    public async Task<Result<Erledigt>> Handle(TotmannAntwortBefehl anfrage, CancellationToken ct)
    {
        var k = await KontextAsync(anfrage.Akteur, anfrage.EinsatzId, FunktionTotmann, teilnehmen: true, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var (z, kraefte) = k.Wert;
        if ((await speicher.TotmannAsync(z.Id, true, ct)).FirstOrDefault(t => t.Id == anfrage.MeldungId) is not { } meldung)
        {
            return Erledigt.Wert;
        }

        Totmannende grund;
        switch (anfrage.Daten.Antwort)
        {
            case "ok" when meldung.KontoId == anfrage.Akteur:
                grund = Totmannende.Ok;
                break;
            case "kontakt" when z.Leitung:
                grund = Totmannende.Leitung;
                break;
            case "ok" or "kontakt":
                return KeineLeitung;
            default:
                return Fehler.Validierung("sicherheit.antwort", "Antwort «ok» oder «kontakt» erwartet.");
        }

        meldung.Beenden(anfrage.Akteur, grund, Jetzt);
        (await speicher.ZustandAsync(z.Id, meldung.KontoId, ct)).Bewegt(Jetzt);
        await speicher.SpeichernAsync(ct);
        var person = Name(kraefte, meldung.KontoId);
        await einsaetze.LoggenAsync(z.Id, anfrage.Akteur, grund == Totmannende.Ok ? "tm_ok" : "tm_kontakt", new Dictionary<string, string> { ["person"] = person }, ct);
        await TotmannBeendetMeldenAsync(z, kraefte, meldung, anfrage.Akteur, ct);
        await einsaetze.GeaendertAsync(z.Id, ct);
        return Erledigt.Wert;
    }

    private async Task TotmannBeendetMeldenAsync(EinsatzZugriffDto z, IReadOnlyList<EinsatzkraftStandDto> kraefte, Totmannmeldung m, Guid? akteur, CancellationToken ct)
    {
        if (m.Eskaliert is null && m.Art == Totmannart.Stillstand)
        {
            return;
        }

        var text = m.Grund switch
        {
            Totmannende.Leitung => "Kontakt hergestellt",
            Totmannende.Ok => "meldet sich: alles in Ordnung",
            Totmannende.Bewegung => "bewegt sich wieder",
            Totmannende.Kontakt => "meldet sich wieder",
            _ => "nicht mehr überwacht",
        };
        var leitung = Leitung(kraefte, m.KontoId).Where(x => x != akteur).ToList();
        await einsaetze.MeldenAsync(leitung, z.Id, "totmann", "Normal", "Totmann beendet", $"{Name(kraefte, m.KontoId)}: {text}", ct);
    }

    // ---------- Prüfung (Warnungen, Temperatur, Totmann) ----------
    private async Task<bool> PruefenAsync(EinsatzZugriffDto z, IReadOnlyList<EinsatzkraftStandDto> kraefte, Sicherheitseinstellungen e, Einsatzsicherheit s, CancellationToken ct)
    {
        var geaendert = false;
        var jetzt = Jetzt;
        if (z.FunktionAn(FunktionWasserzeit))
        {
            var laufend = await speicher.WasserzeitenAsync(z.Id, true, ct);
            if (s.AbrufFaellig(jetzt))
            {
                var punkte = (await orte.PlsAsync(z.Id, ct)).Select(o => (o.Breite, o.Laenge))
                    .Concat(kraefte.Where(x => x is { Breite: not null, Laenge: not null }).Select(x => (x.Breite!.Value, x.Laenge!.Value)))
                    .ToList();
                var t = punkte.Count == 0 ? new WassertemperaturErgebnis(true, null, null, null) : await temperatur.NaechsteAsync(punkte, e.Wasserzeit.UmkreisKm, ct);
                if (s.Gemessen(t.Erreichbar, t.Grad, t.Station, t.Messzeit, jetzt) && s.GradManuell is null)
                {
                    foreach (var w in laufend)
                    {
                        w.Berechnen(e.Wasserzeit, s.Grad, jetzt);
                    }

                    geaendert = true;
                }
            }

            foreach (var w in laufend)
            {
                if (w.NeueStufe(e.Wasserzeit, jetzt) is not { } stufe)
                {
                    continue;
                }

                var name = Name(kraefte, w.KontoId);
                var minuten = Minuten(w.Dauer(jetzt));
                await einsaetze.LoggenAsync(z.Id, w.KontoId, stufe == 2 ? "wz_richtwert" : "wz_vorwarnung", new Dictionary<string, string>
                {
                    ["person"] = name,
                    ["minuten"] = minuten,
                    ["richtwert"] = (w.RichtwertS / 60).ToString(System.Globalization.CultureInfo.InvariantCulture),
                }, ct);
                var empfaenger = Leitung(kraefte, w.KontoId).Append(w.KontoId).Distinct().ToList();
                await einsaetze.MeldenAsync(empfaenger, z.Id, "wasserzeit", e.Wasserzeit.Stufe, "Wasserzeit",
                    stufe == 2 ? $"{name}: Richtwert von {w.RichtwertS / 60} min erreicht ({minuten} min im Wasser)." : $"{name}: {minuten} von {w.RichtwertS / 60} min im Wasser.", ct);
                geaendert = true;
            }
        }

        if (z.FunktionAn(FunktionTotmann))
        {
            geaendert |= await TotmannPruefenAsync(z, kraefte, e, ct);
        }

        return geaendert;
    }

    private async Task<bool> TotmannPruefenAsync(EinsatzZugriffDto z, IReadOnlyList<EinsatzkraftStandDto> kraefte, Sicherheitseinstellungen e, CancellationToken ct)
    {
        var v = e.Totmann;
        var jetzt = Jetzt;
        var geaendert = false;
        var offen = (await speicher.TotmannAsync(z.Id, true, ct)).GroupBy(t => t.KontoId).ToDictionary(g => g.Key, g => g.First());
        var notrufe = (await speicher.NotrufeAsync(z.Id, true, ct)).Select(n => n.KontoId).ToHashSet();
        var imWasser = z.FunktionAn(FunktionWasserzeit) ? (await speicher.WasserzeitenAsync(z.Id, true, ct)).Select(w => w.KontoId).ToHashSet() : [];
        var zustaende = (await speicher.ZustaendeAsync(z.Id, ct)).ToDictionary(x => x.KontoId);
        foreach (var kr in kraefte)
        {
            offen.TryGetValue(kr.KontoId, out var r);
            var grund = Totmannregel.Grund(v, kr.SpezialrolleId, kr.EinrueckoptionId, kr.StandortTeilen, imWasser.Contains(kr.KontoId));
            if (grund is null)
            {
                if (zustaende.TryGetValue(kr.KontoId, out var alt))
                {
                    alt.Ueberwachung(false, jetzt);
                }

                if (r is { NotrufId: null } && r.Beenden(null, Totmannende.Aus, jetzt))
                {
                    await TotmannBeendetMeldenAsync(z, kraefte, r, null, ct);
                    geaendert = true;
                }

                continue;
            }

            var zustand = zustaende.TryGetValue(kr.KontoId, out var vorhanden) ? vorhanden : await speicher.ZustandAsync(z.Id, kr.KontoId, ct);
            zustand.Ueberwachung(true, jetzt);
            if (r is not null)
            {
                geaendert |= await TotmannSchrittAsync(z, kraefte, e, r, notrufe, ct);
                continue;
            }

            if (kr.StandortZeit is not { } standortZeit || notrufe.Contains(kr.KontoId))
            {
                continue;
            }

            var an = zustand.UeberwachtSeit!.Value;
            var letzter = standortZeit > an ? standortZeit : an;
            var still = zustand.AnkerZeit is { } anker && anker > an ? anker : an;
            var name = Name(kraefte, kr.KontoId);
            if (jetzt - letzter >= TimeSpan.FromMinutes(v.VerlorenMin))
            {
                if (!v.Verloren)
                {
                    continue;
                }

                var m = Totmannmeldung.Neu(z.Id, kr.KontoId, Totmannart.Verloren, jetzt, kr.Breite, kr.Laenge, kr.StandortZeit);
                speicher.Hinzufuegen(m);
                var min = Minuten(jetzt - letzter);
                await einsaetze.LoggenAsync(z.Id, kr.KontoId, "tm_verloren", new Dictionary<string, string> { ["person"] = name, ["minuten"] = min, ["grund"] = grund }, ct);
                await einsaetze.MeldenAsync(Leitung(kraefte, kr.KontoId), z.Id, "totmann", v.VerlorenStufe, "Kein Kontakt", $"{name}: seit {min} min keine Standortmeldung", ct);
                geaendert = true;
            }
            else if (jetzt - still >= TimeSpan.FromMinutes(v.StillMin))
            {
                var m = Totmannmeldung.Neu(z.Id, kr.KontoId, Totmannart.Stillstand, jetzt, kr.Breite, kr.Laenge, kr.StandortZeit);
                speicher.Hinzufuegen(m);
                var min = Minuten(jetzt - still);
                await einsaetze.LoggenAsync(z.Id, kr.KontoId, "tm_frage", new Dictionary<string, string> { ["person"] = name, ["minuten"] = min, ["grund"] = grund }, ct);
                await einsaetze.MeldenAsync([kr.KontoId], z.Id, "totmann", "Hoch", "Alles in Ordnung?",
                    $"Du hast dich seit {min} min nicht mehr bewegt. Bitte «OK» antippen, sonst wird die Einsatzleitung alarmiert.", ct);
                geaendert = true;
            }
        }

        return geaendert;
    }

    /// <summary>Offene Rückfrage weiterführen: ohne Antwort an die Einsatzleitung (TM-03), danach Notruf (TM-04).</summary>
    private async Task<bool> TotmannSchrittAsync(EinsatzZugriffDto z, IReadOnlyList<EinsatzkraftStandDto> kraefte, Sicherheitseinstellungen e, Totmannmeldung r, HashSet<Guid> notrufe, CancellationToken ct)
    {
        var v = e.Totmann;
        var jetzt = Jetzt;
        if (r.Art != Totmannart.Stillstand)
        {
            return false;
        }

        var name = Name(kraefte, r.KontoId);
        if (r.Eskaliert is null)
        {
            if (jetzt - r.Beginn < TimeSpan.FromSeconds(v.AntwortS))
            {
                return false;
            }

            r.Eskalieren(jetzt);
            await einsaetze.LoggenAsync(z.Id, r.KontoId, "tm_eskaliert", new Dictionary<string, string> { ["person"] = name }, ct);
            await einsaetze.MeldenAsync(Leitung(kraefte, r.KontoId), z.Id, "totmann", "Hoch", "Totmann",
                $"{name} bewegt sich nicht und antwortet nicht. Bitte Kontakt aufnehmen.", ct);
            return true;
        }

        if (v.NotrufS == 0 || r.NotrufId is not null || !z.FunktionAn(FunktionNotruf) || jetzt - r.Eskaliert.Value < TimeSpan.FromSeconds(v.NotrufS))
        {
            return false;
        }

        if (notrufe.Contains(r.KontoId))
        {
            r.Beenden(null, Totmannende.Notruf, jetzt);
            return true;
        }

        var neu = Notruf.Ausloesen(z.Id, r.KontoId, r.Breite, r.Laenge, jetzt, automatisch: true).Wert;
        speicher.Hinzufuegen(neu);
        notrufe.Add(r.KontoId);
        r.NotrufSetzen(neu.Id);
        r.Beenden(null, Totmannende.Notruf, jetzt);
        await NotrufMeldenAsync(z, kraefte, neu, e, ct);
        return true;
    }

    // ---------- Standortmeldungen (Totmann, automatische Wasserzeit) ----------
    public async Task StandortAsync(StandortMeldung meldung, CancellationToken ct)
    {
        var totmann = meldung.Funktionen.Contains(FunktionTotmann);
        var e = await speicher.EinstellungenAsync(ct);
        var wasser = meldung.Funktionen.Contains(FunktionWasserzeit) && e.Wasserzeit.Automatisch && meldung.AbstandGewaesser is not null && !meldung.Manuell;
        if (!totmann && !wasser)
        {
            return;
        }

        var jetzt = Jetzt;
        var zustand = await speicher.ZustandAsync(meldung.EinsatzId, meldung.KontoId, ct);
        var geaendert = false;
        var beendet = new List<Totmannmeldung>();
        if (totmann)
        {
            var bewegt = zustand.Standort(meldung.Breite, meldung.Laenge, meldung.Genauigkeit, meldung.Bewegung is "bewegt" or "fahrzeug" or "schnell", e.Totmann, jetzt);
            foreach (var r in (await speicher.TotmannAsync(meldung.EinsatzId, true, ct)).Where(t => t.KontoId == meldung.KontoId))
            {
                if (r.Art == Totmannart.Verloren)
                {
                    r.Beenden(null, Totmannende.Kontakt, jetzt);
                    beendet.Add(r);
                }
                else if (bewegt && r.NotrufId is null)
                {
                    r.Beenden(null, Totmannende.Bewegung, jetzt);
                    beendet.Add(r);
                }
                else
                {
                    r.StandortNachfuehren(meldung.Breite, meldung.Laenge, jetzt);
                }
            }
        }

        string? wasserAktion = null;
        Wasserzeit? laufend = null;
        if (wasser)
        {
            laufend = (await speicher.WasserzeitenAsync(meldung.EinsatzId, true, ct)).FirstOrDefault(w => w.KontoId == meldung.KontoId);
            var nahe = meldung.AbstandGewaesser <= e.Wasserzeit.AbstandM && meldung.Bewegung is not ("fahrzeug" or "schnell");
            wasserAktion = zustand.Wasser(nahe, laufend?.Automatisch == true, laufend is not null, e.Wasserzeit, jetzt);
        }

        if (beendet.Count == 0 && wasserAktion is null)
        {
            await speicher.SpeichernAsync(ct);
            return;
        }

        // Für Namen und Leitung: die Kräfte aus Sicht der meldenden Person
        var k = await einsaetze.EinsatzkraefteAsync(meldung.KontoId, meldung.EinsatzId, ct);
        var z = await einsaetze.LadenAsync(meldung.KontoId, meldung.EinsatzId, ct);
        if (!k.IstErfolg || !z.IstErfolg)
        {
            await speicher.SpeichernAsync(ct);
            return;
        }

        var kraefte = k.Wert;
        var name = Name(kraefte, meldung.KontoId);
        if (wasserAktion == "start")
        {
            var person = await PersonAsync(meldung.KontoId, ct);
            var schutz = Wasserzeitregel.Kaelteschutz(e.Wasserzeit, zustand.Kaelteschutz, person);
            var s = await speicher.EinsatzAsync(meldung.EinsatzId, ct);
            var w = Wasserzeit.Starten(meldung.EinsatzId, meldung.KontoId, schutz, true, null, jetzt, e.Wasserzeit, s.Grad);
            speicher.Hinzufuegen(w);
            zustand.WasserZuruecksetzen();
            await speicher.SpeichernAsync(ct);
            await einsaetze.LoggenAsync(meldung.EinsatzId, meldung.KontoId, "wz_auto_start", new Dictionary<string, string>
            {
                ["person"] = name,
                ["kaelteschutz"] = schutz,
                ["minuten"] = (w.RichtwertS / 60).ToString(System.Globalization.CultureInfo.InvariantCulture),
            }, ct);
            await WasserstatusAsync(meldung.EinsatzId, meldung.KontoId, true, null, ct);
            geaendert = true;
        }
        else if (wasserAktion == "stopp" && laufend is not null)
        {
            laufend.Beenden(null, jetzt);
            zustand.WasserZuruecksetzen();
            await speicher.SpeichernAsync(ct);
            await einsaetze.LoggenAsync(meldung.EinsatzId, meldung.KontoId, "wz_auto_ende", new Dictionary<string, string> { ["person"] = name, ["minuten"] = Minuten(laufend.Dauer(jetzt)) }, ct);
            await WasserstatusAsync(meldung.EinsatzId, meldung.KontoId, false, null, ct);
            geaendert = true;
        }
        else
        {
            await speicher.SpeichernAsync(ct);
        }

        foreach (var r in beendet)
        {
            await einsaetze.LoggenAsync(meldung.EinsatzId, meldung.KontoId, r.Grund == Totmannende.Kontakt ? "tm_wieder" : "tm_bewegt", new Dictionary<string, string> { ["person"] = name }, ct);
            await TotmannBeendetMeldenAsync(z.Wert, kraefte, r, null, ct);
            geaendert = true;
        }

        if (geaendert)
        {
            await einsaetze.GeaendertAsync(meldung.EinsatzId, ct);
        }
    }

    // ---------- Hilfen ----------
    private async Task<Result<(EinsatzZugriffDto Einsatz, IReadOnlyList<EinsatzkraftStandDto> Kraefte)>> KontextAsync(
        Guid akteur, Guid einsatzId, string? funktion, bool teilnehmen, CancellationToken ct)
    {
        var geladen = await einsaetze.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var z = geladen.Wert;
        if (funktion is not null && !z.FunktionAn(funktion))
        {
            return FunktionAus;
        }

        if (teilnehmen && !z.Teilnehmend)
        {
            return KeineTeilnahme;
        }

        var kraefte = await einsaetze.EinsatzkraefteAsync(akteur, einsatzId, ct);
        if (!kraefte.IstErfolg)
        {
            return kraefte.Fehler!;
        }

        return (z, kraefte.Wert);
    }

    /// <summary>Wasserzeit für sich selbst oder (nur Einsatzleitung) für eine andere teilnehmende Person.</summary>
    private async Task<Result<(EinsatzZugriffDto Einsatz, IReadOnlyList<EinsatzkraftStandDto> Kraefte, Guid Ziel)>> WasserzeitKontextAsync(
        Guid akteur, Guid einsatzId, Guid? kontoId, CancellationToken ct)
    {
        var k = await KontextAsync(akteur, einsatzId, FunktionWasserzeit, teilnehmen: true, ct);
        if (!k.IstErfolg)
        {
            return k.Fehler!;
        }

        var (z, kraefte) = k.Wert;
        var ziel = kontoId ?? akteur;
        if (ziel != akteur && !z.Leitung)
        {
            return KeineLeitung;
        }

        if (kraefte.All(x => x.KontoId != ziel))
        {
            return PersonFehlt;
        }

        return (z, kraefte, ziel);
    }

    private async Task<Kaelteschutzvorgabe> PersonAsync(Guid kontoId, CancellationToken ct)
    {
        if (await speicher.KaelteschutzAsync(kontoId, ct) is { } vorhanden)
        {
            return vorhanden;
        }

        var neu = Kaelteschutzvorgabe.Neu(kontoId);
        speicher.Hinzufuegen(neu);
        return neu;
    }

    private static IEnumerable<Kraft> Kraefte(IEnumerable<EinsatzkraftStandDto> kraefte) =>
        kraefte.Select(k => new Kraft(k.KontoId, k.Leitung, k.Breite, k.Laenge));

    private static List<Guid> Leitung(IEnumerable<EinsatzkraftStandDto> kraefte, Guid ohne) =>
        kraefte.Where(k => k.Leitung && k.KontoId != ohne).Select(k => k.KontoId).ToList();

    private static string Name(IEnumerable<EinsatzkraftStandDto> kraefte, Guid kontoId) =>
        kraefte.FirstOrDefault(k => k.KontoId == kontoId)?.Name ?? "?";

    private static string Minuten(TimeSpan dauer) =>
        Math.Max(1, (int)Math.Floor(dauer.TotalMinutes)).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
